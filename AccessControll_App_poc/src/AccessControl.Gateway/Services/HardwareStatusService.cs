using System.Collections.Concurrent;
using AccessControl.Application.Features.ScpHardwareStatus.DTOs;
using AccessControl.Application.Features.ScpHardwareStatus.Interfaces;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Enums.Scps;
using AccessControl.Infrastructure.Aero.Messages;
using AccessControl.Infrastructure.Aero.Sessions;

namespace AccessControl.Gateway.Services;

/// <summary>
/// Live hardware state (spec §8.3; step 4c). Every <see cref="PollInterval"/> it asks each accepted, online controller
/// for SIO status (404) and ACR status (407); a change-of-state transaction (2:x SIO comm, 7:x CoS, 9:x door) asks
/// again for that controller right away. Replies are stored as reported in <c>ScpHardwareStates</c> and read by the
/// Web's controller workspace. The reply loop never waits for the database: each reply is saved on its own task.
/// </summary>
internal sealed partial class HardwareStatusService(
    IServiceScopeFactory scopeFactory,
    HardwareStatusRequests requests,
    TimeProvider timeProvider,
    IHostApplicationLifetime lifetime,
    ILogger<HardwareStatusService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RefreshDebounce = TimeSpan.FromSeconds(2);
    private const short DoorSio = -1;

    /// <summary>Last known request sizes per driver SCP ID, so an event can trigger a refresh without a database read.</summary>
    private readonly ConcurrentDictionary<int, HardwareStatusTargetDto> _targets = new();
    private readonly ConcurrentDictionary<int, DateTimeOffset> _lastRefresh = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval, timeProvider);
        try
        {
            do
            {
                await PollAllAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host is stopping.
        }
    }

    /// <summary>A transaction that changes hardware state: ask that controller again (at most once per debounce window).</summary>
    public void OnTransaction(TransactionReply transaction)
    {
        if (!HardwareStatusRequests.ChangesHardwareState(transaction.TransactionType)
            || !_targets.TryGetValue(transaction.ScpNumber, out var target))
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        if (_lastRefresh.TryGetValue(target.DriverScpId, out var last) && now - last < RefreshDebounce)
        {
            return;
        }

        _lastRefresh[target.DriverScpId] = now;
        requests.Request((short)target.DriverScpId, target.SioCount, target.AcrCount);
    }

    public void OnConnectionLost(int driverScpId)
    {
        _targets.TryRemove(driverScpId, out _);
        _lastRefresh.TryRemove(driverScpId, out _);
    }

    public void OnSioStatus(SioStatusReply reply)
    {
        var at = reply.ReceivedAtUtc;
        var rows = new List<HardwareStateDto>
        {
            new(HardwareElementKind.Sio, reply.SioNumber, 0, reply.CommStatus, reply.CabinetTamperStatus, reply.PowerStatus, 0, at),
        };
        rows.AddRange(reply.InputStatus.Select((status, index) => Row(HardwareElementKind.Input, reply.SioNumber, index, status, at)));
        rows.AddRange(reply.OutputStatus.Select((status, index) => Row(HardwareElementKind.Output, reply.SioNumber, index, status, at)));
        rows.AddRange(reply.ReaderStatus.Select((status, index) => Row(HardwareElementKind.Reader, reply.SioNumber, index, status, at)));

        Save(reply.ScpNumber, rows);
    }

    public void OnAcrStatus(AcrStatusReply reply) =>
        Save(reply.ScpNumber,
        [
            new(HardwareElementKind.Door, DoorSio, reply.AcrNumber, reply.DoorStatus, reply.AccessPointStatus, reply.Mode, reply.StrikeStatus, reply.ReceivedAtUtc),
        ]);

    private static HardwareStateDto Row(HardwareElementKind kind, short sio, int number, short status, DateTimeOffset at) =>
        new(kind, sio, (short)number, status, 0, 0, 0, at);

    private async Task PollAllAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<HardwareStatusTargetDto> targets;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            targets = await scope.ServiceProvider.GetRequiredService<IScpHardwareStatusService>().ListTargetsAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogPollFailed(logger, exception);
            return;
        }

        foreach (var stale in _targets.Keys.Except(targets.Select(target => target.DriverScpId)))
        {
            _targets.TryRemove(stale, out _);
        }

        foreach (var target in targets)
        {
            _targets[target.DriverScpId] = target;
            requests.Request((short)target.DriverScpId, target.SioCount, target.AcrCount);
        }
    }

    private void Save(int driverScpId, IReadOnlyList<HardwareStateDto> rows)
    {
        var stopping = lifetime.ApplicationStopping;
        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<IScpHardwareStatusService>();
                if (!await service.RecordAsync(driverScpId, rows, stopping))
                {
                    LogNotAccepted(logger, driverScpId);
                }
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                // Gateway is stopping.
            }
            catch (Exception exception)
            {
                LogSaveFailed(logger, driverScpId, exception);
            }
        }, stopping);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "SCP {DriverScpId}: status reply for a controller that is not accepted and online — not stored.")]
    private static partial void LogNotAccepted(ILogger logger, int driverScpId);

    [LoggerMessage(Level = LogLevel.Error, Message = "SCP {DriverScpId}: storing the hardware status failed.")]
    private static partial void LogSaveFailed(ILogger logger, int driverScpId, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Listing controllers for the hardware status poll failed.")]
    private static partial void LogPollFailed(ILogger logger, Exception exception);
}
