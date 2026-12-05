using System.Collections.Concurrent;
using AccessControl.Application.Features.ScpProvisioning.DTOs;
using AccessControl.Application.Features.ScpProvisioning.Interfaces;
using AccessControl.Application.Features.Scps;
using AccessControl.Domain.Enums.Scps;
using AccessControl.Infrastructure.Aero.Configuration;
using AccessControl.Infrastructure.Aero.Provisioning;
using AccessControl.Infrastructure.Aero.Sessions;

namespace AccessControl.Gateway.Services;

/// <summary>
/// The apply engine (docs/plans/step-4-publish-and-provisioning.md steps 14–15; spec §5.3, §3.7 rule 3): brings every
/// accepted, connected controller to its latest published version.
/// <list type="bullet">
/// <item>On each new session: one run for the latest compiled version — verify (1853, 1851), download only when the
/// config marker differs, then marker + save to flash — followed by 303 (event reporting) whatever the outcome.</item>
/// <item>While connected: a version published later is applied within ~<see cref="Interval"/>.</item>
/// <item>A lost connection cancels the run (Interrupted); the next session starts again from verify.</item>
/// </list>
/// A failed run is not retried in the same session (publish again or reconnect). Database work for a run happens on the
/// run's own task; the reply loop only completes awaited commands.
/// </summary>
internal sealed partial class ConfigurationApplyService(
    IServiceScopeFactory scopeFactory,
    ConfigurationApplier applier,
    ControllerAcceptance acceptance,
    TimeProvider timeProvider,
    IHostApplicationLifetime lifetime,
    ILogger<ConfigurationApplyService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    /// <summary>How long a new session waits for its latest version to be compiled before event reporting is turned on anyway.</summary>
    private static readonly TimeSpan CompileWait = TimeSpan.FromSeconds(30);

    /// <summary>How often a connected controller's clock is set again (spec §6.2: daily).</summary>
    private static readonly TimeSpan ClockSyncInterval = TimeSpan.FromHours(24);

    private readonly ConcurrentDictionary<int, Session> _sessions = new();
    private readonly SemaphoreSlim _wake = new(0, int.MaxValue);

    /// <summary>The controller was accepted under <paramref name="driverScpId"/> (after 1107 … 302 and 318 if needed).</summary>
    public void OnAccepted(short driverScpId, Guid scpId, short scpNumber)
    {
        var session = new Session(driverScpId, scpId, scpNumber, timeProvider.GetUtcNow());
        if (_sessions.TryRemove(driverScpId, out var previous))
        {
            previous.End();
        }

        _sessions[driverScpId] = session;
        _wake.Release();
    }

    public void OnConnectionLost(int driverScpId)
    {
        if (_sessions.TryRemove(driverScpId, out var session))
        {
            session.End();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await CloseRunsOfEarlierProcessAsync(stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                foreach (var session in _sessions.Values)
                {
                    await CheckAsync(session, stoppingToken);
                }

                await _wake.WaitAsync(Interval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host is stopping.
        }
    }

    private async Task CloseRunsOfEarlierProcessAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var closed = await scope.ServiceProvider.GetRequiredService<IScpProvisioningService>().CloseRunningApplyRunsAsync(cancellationToken);
            if (closed > 0)
            {
                LogClosedRuns(logger, closed);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogCycleFailed(logger, exception);
        }
    }

    private async Task CheckAsync(Session session, CancellationToken cancellationToken)
    {
        if (session.IsRunning || session.Token.IsCancellationRequested)
        {
            return;
        }

        SyncClockDaily(session);

        ApplyTargetDto? target;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            target = await scope.ServiceProvider.GetRequiredService<IScpProvisioningService>().GetApplyTargetAsync(session.ScpId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogCycleFailed(logger, exception);  // e.g. the database is unreachable: try again on the next tick
            return;
        }

        if (target is null || (!target.IsCompiled && target.CompileError is not null))
        {
            // Nothing published, or the latest version cannot be compiled (shown on the controller page).
            EnableReporting(session);
            return;
        }

        if (!target.IsCompiled)
        {
            // Published moments ago: the compile service picks it up within seconds.
            if (timeProvider.GetUtcNow() - session.StartedAtUtc >= CompileWait)
            {
                EnableReporting(session);
            }

            return;
        }

        if (session.AttemptedVersion >= target.Version)
        {
            EnableReporting(session);
            return;
        }

        // Marked running before the task starts, so the run cannot finish before it is marked.
        session.Start(target.Version);
        _ = Task.Run(() => RunAsync(session, target), CancellationToken.None);
    }

    private async Task RunAsync(Session session, ApplyTargetDto target)
    {
        var stopping = lifetime.ApplicationStopping;
        Guid? runId = null;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var provisioning = scope.ServiceProvider.GetRequiredService<IScpProvisioningService>();
            var input = await provisioning.GetApplyInputAsync(target.VersionId, stopping);
            if (input is null)
            {
                return;  // deleted meanwhile; the next tick sees the new state
            }

            runId = await provisioning.StartApplyRunAsync(session.ScpId, input.Version, stopping);
            LogRunStarted(logger, session.DriverScpId, session.ScpNumber, input.Version);

            var (outcome, failedOrder, reason) = await ApplyAsync(session, input, runId.Value, stopping);
            await provisioning.FinishApplyRunAsync(runId.Value, outcome, failedOrder, reason, stopping);
            LogRunFinished(logger, session.DriverScpId, input.Version, outcome, reason ?? "—");
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Gateway is stopping: the next start closes the run as Interrupted.
        }
        catch (Exception exception)
        {
            LogRunFailed(logger, session.DriverScpId, target.Version, exception);
            if (runId is { } id)
            {
                await TryFinishAsync(id, $"Gateway error: {exception.Message}", stopping);
            }
        }
        finally
        {
            session.Finish();
            if (!session.Token.IsCancellationRequested)
            {
                EnableReporting(session);
            }

            _wake.Release();
        }
    }

    private async Task<ApplyResult> ApplyAsync(Session session, ApplyInputDto input, Guid runId, CancellationToken stopping)
    {
        // Commands address the controller by the SCP number inside each structure, which is the record's number. Until
        // the controller reconnects under that number (318 was sent), they would reach no controller (open item D4).
        if (session.DriverScpId != input.ScpNumber)
        {
            return new ApplyResult(ScpApplyOutcome.Interrupted, null,
                $"The controller is connected as SCP {session.DriverScpId}; version {input.Version} is applied once it reconnects as SCP {input.ScpNumber} (set with 318).");
        }

        // Recompiled from the same snapshots (deterministic) so the structures can be posted; the hash proves they are
        // exactly the commands the Commands page shows for this version.
        var compiled = ScpConfigurationCompiler.Compile(
            ScpSnapshotBuilder.FromJson(input.SnapshotJson),
            input.EarlierSnapshotsJson.Select(ScpSnapshotBuilder.FromJson).ToList());
        if (!string.Equals(compiled.CommandHash, input.CommandHash, StringComparison.OrdinalIgnoreCase))
        {
            return new ApplyResult(ScpApplyOutcome.Failed, null,
                $"The Gateway now compiles version {input.Version} differently from when it was published (compiler changed). Publish again to apply the current commands.");
        }

        var request = new ApplyRequest(input.Version, input.CommandHash, compiled.Configuration.ToList());
        return await applier.ApplyAsync(session.DriverScpId, request, new Recorder(scopeFactory, runId, stopping), session.Token);
    }

    private async Task TryFinishAsync(Guid runId, string reason, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IScpProvisioningService>()
                .FinishApplyRunAsync(runId, ScpApplyOutcome.Failed, null, reason, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogCycleFailed(logger, exception);
        }
    }

    /// <summary>
    /// 302 every <see cref="ClockSyncInterval"/> while the controller stays connected (spec §6.2): an IP Client controller can
    /// stay connected for weeks, and its clock time-stamps every event and evaluates every schedule. Never during a run,
    /// so it cannot slip between the configuration commands.
    /// </summary>
    private void SyncClockDaily(Session session)
    {
        var now = timeProvider.GetUtcNow();
        if (now - session.LastClockSyncUtc < ClockSyncInterval)
        {
            return;
        }

        session.LastClockSyncUtc = now;  // also after a refused post: retried on the next day, not every tick
        if (acceptance.SyncClock(session.DriverScpId))
        {
            LogClockSynced(logger, session.DriverScpId);
        }
    }

    /// <summary>303 once per session, after its first run (spec §5.3: event reporting follows the configuration).</summary>
    private void EnableReporting(Session session)
    {
        if (session.TryMarkReportingEnabled())
        {
            acceptance.EnableTransactionReporting(session.DriverScpId);
        }
    }

    /// <summary>Writes each step in its own scope as it happens (the run log stays complete if the Gateway stops).</summary>
    private sealed class Recorder(IServiceScopeFactory scopeFactory, Guid runId, CancellationToken cancellationToken) : IApplyRecorder
    {
        public async Task RecordAsync(ApplyStepResult step)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IScpProvisioningService>().RecordApplyStepAsync(
                runId,
                new ApplyStepDto(step.Order, (short)step.Command, step.Target, step.Result, step.Tag, step.Detail, step.AtUtc),
                cancellationToken);
        }
    }

    /// <summary>One connection of one controller; ended (cancelled) when the connection is lost or replaced.</summary>
    private sealed class Session(short driverScpId, Guid scpId, short scpNumber, DateTimeOffset startedAtUtc)
    {
        private readonly CancellationTokenSource _cancellation = new();
        private readonly Lock _lock = new();
        private bool _running;
        private bool _reportingEnabled;

        public short DriverScpId { get; } = driverScpId;

        public Guid ScpId { get; } = scpId;

        public short ScpNumber { get; } = scpNumber;

        public DateTimeOffset StartedAtUtc { get; } = startedAtUtc;

        /// <summary>The acceptance sequence sent 302 when the session started; read and written by the loop only.</summary>
        public DateTimeOffset LastClockSyncUtc { get; set; } = startedAtUtc;

        public CancellationToken Token => _cancellation.Token;

        /// <summary>The highest version a run was started for in this session (not retried after a failure).</summary>
        public int AttemptedVersion { get; private set; }

        public bool IsRunning
        {
            get
            {
                lock (_lock)
                {
                    return _running;
                }
            }
        }

        public void Start(int version)
        {
            lock (_lock)
            {
                AttemptedVersion = version;
                _running = true;
            }
        }

        public void Finish()
        {
            lock (_lock)
            {
                _running = false;
            }
        }

        public bool TryMarkReportingEnabled()
        {
            lock (_lock)
            {
                if (_reportingEnabled || _cancellation.IsCancellationRequested)
                {
                    return false;
                }

                _reportingEnabled = true;
                return true;
            }
        }

        public void End() => _cancellation.Cancel();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Count} apply run(s) left running by the previous Gateway process marked Interrupted.")]
    private static partial void LogClosedRuns(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {DriverScpId}: apply run for SCP {ScpNumber} version {Version} started.")]
    private static partial void LogRunStarted(ILogger logger, int driverScpId, short scpNumber, int version);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {DriverScpId}: apply run for version {Version} finished {Outcome}. {Reason}")]
    private static partial void LogRunFinished(ILogger logger, int driverScpId, int version, ScpApplyOutcome outcome, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "SCP {DriverScpId}: apply run for version {Version} failed with an error.")]
    private static partial void LogRunFailed(ILogger logger, int driverScpId, int version, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {DriverScpId}: daily clock sync (302) posted.")]
    private static partial void LogClockSynced(ILogger logger, int driverScpId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Apply engine cycle failed; retrying on the next tick.")]
    private static partial void LogCycleFailed(ILogger logger, Exception exception);
}
