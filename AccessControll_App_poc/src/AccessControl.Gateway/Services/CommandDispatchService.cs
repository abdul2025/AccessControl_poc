using System.Collections.Concurrent;
using AccessControl.Application.Features.ControllerCommands.DTOs;
using AccessControl.Application.Features.ControllerCommands.Interfaces;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Enums.ControllerCommands;
using AccessControl.Infrastructure.Aero.Messages;
using AccessControl.Infrastructure.Aero.Sessions;

namespace AccessControl.Gateway.Services;

/// <summary>
/// Sends the command outbox (spec §3.3 ControllerCommands, §3.7 rule 9): every <see cref="Interval"/> it posts the
/// pending commands of accepted, online controllers and completes them from the controller's command status. A
/// command that is not sent within its pending lifetime fails; one posted but unanswered fails on timeout, on
/// connection loss, or when the Gateway restarts.
/// </summary>
/// <remarks>
/// All database work for the outbox runs one call at a time (<see cref="_gate"/>), so a command is always stored as
/// Sent before its status reply is applied. The reply loop never waits: replies are handed to their own task.
/// </remarks>
internal sealed partial class CommandDispatchService(
    IServiceScopeFactory scopeFactory,
    ReaderLinkingCommands readerLinking,
    CardSimulationCommands cardSimulation,
    TimeProvider timeProvider,
    IHostApplicationLifetime lifetime,
    ILogger<CommandDispatchService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan EarlyReplyLifetime = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Outbox commands posted and not yet answered, by (driver SCP ID, tag); other commands' replies are ignored.</summary>
    private readonly ConcurrentDictionary<(int ScpNumber, int Tag), byte> _posted = new();

    /// <summary>Status replies that arrived before their command was registered as posted (the driver is asynchronous).</summary>
    private readonly ConcurrentDictionary<(int ScpNumber, int Tag), (bool Ok, string Status, DateTimeOffset At)> _early = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Commands posted by an earlier Gateway run can no longer be matched to a reply.
            var orphaned = await RunLockedAsync(
                service => service.FailSentAsync(null, "The Gateway restarted before the controller answered.", stoppingToken), stoppingToken);
            if (orphaned > 0)
            {
                LogOrphaned(logger, orphaned);
            }

            using var timer = new PeriodicTimer(Interval, timeProvider);
            do
            {
                await DispatchAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host is stopping.
        }
    }

    /// <summary>A command status reply (any command); only outbox commands are handled.</summary>
    public void OnCommandStatus(CommandStatusReply reply)
    {
        var key = (reply.ScpNumber, reply.Tag);
        var status = AeroCodes.CommandStatus(reply.Status);
        if (_posted.TryRemove(key, out _))
        {
            Complete(key, reply.IsOk, status);
        }
        else
        {
            _early[key] = (reply.IsOk, status, timeProvider.GetUtcNow());
        }
    }

    /// <summary>The driver gave no command status within the timeout.</summary>
    public void OnCommandUnanswered(int scpNumber, int tag)
    {
        if (_posted.TryRemove((scpNumber, tag), out _))
        {
            Complete((scpNumber, tag), ok: false, "no answer from the controller in time");
        }
    }

    public void OnConnectionLost(int driverScpId)
    {
        foreach (var key in _posted.Keys.Where(key => key.ScpNumber == driverScpId))
        {
            _posted.TryRemove(key, out _);
        }

        Run(async token =>
        {
            var failed = await RunLockedAsync(
                service => service.FailSentAsync(driverScpId, "The connection to the controller was lost before it answered.", token), token);
            if (failed > 0)
            {
                LogFailedOnConnectionLost(logger, driverScpId, failed);
            }
        });
    }

    private async Task DispatchAsync(CancellationToken cancellationToken)
    {
        PruneEarlyReplies();
        try
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<IControllerCommandDispatchService>();
                foreach (var command in await service.TakeDispatchableAsync(cancellationToken))
                {
                    await PostAsync(service, command, cancellationToken);
                }
            }
            finally
            {
                _gate.Release();
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // E.g. the database is unreachable: try again on the next tick.
            LogCycleFailed(logger, exception);
        }
    }

    private async Task PostAsync(IControllerCommandDispatchService service, DispatchableCommandDto command, CancellationToken cancellationToken)
    {
        var driverScpId = (short)command.DriverScpId;
        Result<int> posted = command.Kind switch
        {
            ControllerCommandKind.StartReaderLinking => readerLinking.Start(driverScpId, command.AcrNumber),
            ControllerCommandKind.AbortReaderLinking => readerLinking.Abort(driverScpId, command.AcrNumber),
            ControllerCommandKind.SimulateCardReadRaw or ControllerCommandKind.SimulateCardRead => PostSimulatedRead(driverScpId, command),
            _ => Result<int>.Failure("ControllerCommand.UnknownKind", $"Unknown command kind {command.Kind}."),
        };

        if (posted.IsFailure)
        {
            LogPostFailed(logger, command.DriverScpId, command.Kind, command.AcrNumber, posted.ErrorMessage!);
            await service.FailAsync(command.Id, $"Not sent: {posted.ErrorMessage}", cancellationToken);
            return;
        }

        var key = (command.DriverScpId, posted.Value);
        await service.MarkSentAsync(command.Id, command.DriverScpId, posted.Value, cancellationToken);
        LogPosted(logger, command.DriverScpId, command.Kind, command.AcrNumber, command.TargetName, posted.Value);

        // Stored as Sent first. From here a reply is matched by OnCommandStatus; one that arrived before this point was
        // parked in _early and is applied now (whoever removes the key from _posted completes the command).
        _posted[key] = 0;
        if (_early.TryRemove(key, out var early) && _posted.TryRemove(key, out _))
        {
            await service.CompleteAsync(key.DriverScpId, key.Value, early.Ok, Reason(early.Status), cancellationToken);
        }
    }

    /// <summary>342 / 331 with <c>e_time</c> = now + <see cref="CardSimulationCommands.Validity"/>, so it can never run later.</summary>
    private Result<int> PostSimulatedRead(short driverScpId, DispatchableCommandDto command)
    {
        if (command.Card is not { } card)
        {
            return Result<int>.Failure("ControllerCommand.MissingCard", "The simulated read has no card data.");
        }

        var expiresAtUtc = timeProvider.GetUtcNow() + CardSimulationCommands.Validity;
        LogSimulatedRead(logger, command.DriverScpId, command.TargetName, CardSimulationCommands.Describe(driverScpId, command.AcrNumber, card, expiresAtUtc));
        return cardSimulation.Post(driverScpId, command.AcrNumber, card, expiresAtUtc);
    }

    private void Complete((int ScpNumber, int Tag) key, bool ok, string status) =>
        Run(async token =>
        {
            var completed = await RunLockedAsync(service => service.CompleteAsync(key.ScpNumber, key.Tag, ok, Reason(status), token), token);
            if (completed)
            {
                LogCompleted(logger, key.ScpNumber, key.Tag, status);
            }
        });

    private static string Reason(string status) => $"The controller answered: {status}.";

    private async Task<T> RunLockedAsync<T>(Func<IControllerCommandDispatchService, Task<T>> work, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            return await work(scope.ServiceProvider.GetRequiredService<IControllerCommandDispatchService>());
        }
        finally
        {
            _gate.Release();
        }
    }

    private void Run(Func<CancellationToken, Task> work)
    {
        var stopping = lifetime.ApplicationStopping;
        _ = Task.Run(async () =>
        {
            try
            {
                await work(stopping);
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                // Gateway is stopping.
            }
            catch (Exception exception)
            {
                LogUpdateFailed(logger, exception);
            }
        }, stopping);
    }

    private void PruneEarlyReplies()
    {
        var now = timeProvider.GetUtcNow();
        foreach (var (key, early) in _early)
        {
            if (now - early.At > EarlyReplyLifetime)
            {
                _early.TryRemove(key, out _);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {DriverScpId}: outbox {Kind} on ACR {AcrNumber} ('{Target}') posted (tag {Tag}).")]
    private static partial void LogPosted(ILogger logger, int driverScpId, ControllerCommandKind kind, short acrNumber, string target, int tag);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {DriverScpId}: simulated card read at '{Target}': {CommandText}")]
    private static partial void LogSimulatedRead(ILogger logger, int driverScpId, string target, string commandText);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SCP {DriverScpId}: outbox {Kind} on ACR {AcrNumber} could not be posted. {Reason}")]
    private static partial void LogPostFailed(ILogger logger, int driverScpId, ControllerCommandKind kind, short acrNumber, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {DriverScpId}: outbox command (tag {Tag}) completed: {Status}.")]
    private static partial void LogCompleted(ILogger logger, int driverScpId, int tag, string status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Count} outbox command(s) were still waiting for a reply from an earlier Gateway run — marked failed.")]
    private static partial void LogOrphaned(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SCP {DriverScpId}: connection lost — {Count} outbox command(s) waiting for a reply marked failed.")]
    private static partial void LogFailedOnConnectionLost(ILogger logger, int driverScpId, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox dispatch cycle failed; retrying in a few seconds.")]
    private static partial void LogCycleFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Updating an outbox command failed.")]
    private static partial void LogUpdateFailed(ILogger logger, Exception exception);
}
