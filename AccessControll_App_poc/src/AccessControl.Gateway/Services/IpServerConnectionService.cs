using AccessControl.Application.Features.ScpProvisioning.DTOs;
using AccessControl.Application.Features.ScpProvisioning.Interfaces;
using AccessControl.Infrastructure.Aero.Driver;
using AccessControl.Infrastructure.Aero.Sessions;

namespace AccessControl.Gateway.Services;

/// <summary>
/// Keeps the driver's IP Server connections equal to the IP Server controller records (spec §5.4;
/// docs/plans/step-4e-ip-server-connections.md). <see cref="DriverLifetimeService"/> calls <see cref="SyncAsync"/> once
/// before the IP Client listener opens (spec §5.0 rule 5); afterwards it runs every 10 s, so a record added, deleted,
/// readdressed, renumbered or switched to IP Client is picked up without restarting the Gateway. The driver itself
/// redials a connected record until the controller answers; the ID report is handled by
/// <see cref="ControllerProvisioningService"/>. Available IP Server controllers (entered by address, no record yet) are
/// connected the same way until their ID report has been read.
/// </summary>
internal sealed partial class IpServerConnectionService(
    IServiceScopeFactory scopeFactory,
    IpServerConnections connections,
    ControllerSessionTracker sessions,
    ControllerProvisioningService provisioning,
    ActivityRecorder activity,
    TimeProvider timeProvider,
    ILogger<IpServerConnectionService> logger) : BackgroundService
{
    private static readonly TimeSpan SyncInterval = TimeSpan.FromSeconds(10);

    private readonly SemaphoreSlim _sync = new(1, 1);

    /// <summary>Last problem reported per record, so a lasting problem is one activity row, not one every 10 s.</summary>
    private readonly Dictionary<Guid, string> _reportedProblems = [];

    /// <summary>Brings the driver's IP Server connections in line with the database.</summary>
    public async Task SyncAsync(CancellationToken cancellationToken)
    {
        await _sync.WaitAsync(cancellationToken);
        try
        {
            IReadOnlyList<IpServerTargetDto> targets;
            IReadOnlyList<PendingIpServerDto> pendings;
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                var database = scope.ServiceProvider.GetRequiredService<IScpProvisioningService>();
                targets = await database.ListIpServerTargetsAsync(cancellationToken);
                pendings = await database.ListPendingIpServersAsync(cancellationToken);
            }

            var desired = targets.ToDictionary(target => target.ScpId);
            var waiting = pendings.ToDictionary(pending => pending.PendingScpId);

            foreach (var connection in connections.Current)
            {
                if (connection.IsIdentityOnly)
                {
                    if (!waiting.ContainsKey(connection.ScpId))
                    {
                        Remove(connection, "it was removed from the available controllers or its identity has been read");
                    }

                    continue;
                }

                if (desired.TryGetValue(connection.ScpId, out var target)
                    && target.ScpNumber == connection.ScpNumber
                    && string.Equals(target.Host, connection.Host, StringComparison.OrdinalIgnoreCase)
                    && target.Port == connection.Port)
                {
                    continue;
                }

                Remove(connection, target is null ? "the record was deleted or is no longer IP Server" : "its SCP number or address changed");
            }

            var connectedIds = connections.Current.Select(connection => connection.ScpId).ToHashSet();
            foreach (var target in targets.Where(target => !connectedIds.Contains(target.ScpId)))
            {
                Add(target);
            }

            foreach (var pending in pendings.Where(pending => !connectedIds.Contains(pending.PendingScpId)))
            {
                AddPending(pending);
            }

            foreach (var gone in _reportedProblems.Keys.Where(id => !desired.ContainsKey(id) && !waiting.ContainsKey(id)).ToList())
            {
                _reportedProblems.Remove(gone);
            }
        }
        finally
        {
            _sync.Release();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SyncInterval, timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await SyncAsync(stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    LogSyncFailed(logger, exception);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Gateway is stopping; 203 closes every channel.
        }
    }

    private void Add(IpServerTargetDto target)
    {
        // One SCP ID space for both modes (spec §5.0): an IP Client controller may hold this number right now.
        if (sessions.IsOnline(target.ScpNumber))
        {
            ReportProblem(target,
                $"SCP {target.ScpNumber} '{target.Name}' (IP Server, {target.Host}:{target.Port}) is not connected yet: an IP Client controller is online under driver ID {target.ScpNumber}. It is connected once that controller disconnects.");
            return;
        }

        var connected = connections.Connect(target);
        if (connected.IsFailure)
        {
            ReportProblem(target, connected.ErrorMessage!);
            return;
        }

        var connection = connected.Value!;
        _reportedProblems.Remove(target.ScpId);
        activity.OnIpServerConnected(connection.ScpNumber, connection.ScpId);
        activity.OnProvisioning(connection.ScpNumber, connection.ScpId,
            $"IP Server: connecting to {connection.Host}:{connection.Port} — 12 (channel {connection.ChannelId}), 1013 \"{connection.CommString}\", 1116 / 1107 / 1105 (pre-connect), 207 attach. The driver retries until the controller answers.",
            isProblem: false,
            new { connection.ChannelId, connection.Host, connection.Port, connection.CommString, Outcome = "IpServerConnecting" });
    }

    /// <summary>12 / 1013 / 207 only, under a temporary number: the ID report is read, nothing is configured.</summary>
    private void AddPending(PendingIpServerDto pending)
    {
        var name = $"available controller at {pending.Host}:{pending.Port}";
        if (connections.NextFreeIdentityNumber() is not { } number)
        {
            ReportProblem(new IpServerTargetDto(pending.PendingScpId, 0, name, pending.Host, pending.Port, Allocation: null),
                $"The {name} is not connected: no temporary SCP number is free (Aero:IpClientIdRangeHigh leaves no room).");
            return;
        }

        var target = new IpServerTargetDto(pending.PendingScpId, number, name, pending.Host, pending.Port, Allocation: null);
        var connected = connections.Connect(target);
        if (connected.IsFailure)
        {
            ReportProblem(target, connected.ErrorMessage!);
            return;
        }

        var connection = connected.Value!;
        _reportedProblems.Remove(pending.PendingScpId);
        activity.OnProvisioning(connection.ScpNumber, null,
            $"Available controllers: connecting to {connection.Host}:{connection.Port} to read its ID report — 12 (channel {connection.ChannelId}), 1013 \"{connection.CommString}\", 207 attach, temporary SCP {connection.ScpNumber}. Nothing is configured; the driver retries until it answers.",
            isProblem: false,
            new { connection.ChannelId, connection.Host, connection.Port, connection.CommString, Outcome = "IpServerIdentifying" });
    }

    private void Remove(IpServerConnection connection, string reason)
    {
        connections.Disconnect(connection.ScpId);
        activity.OnProvisioning(connection.ScpNumber, connection.IsIdentityOnly ? null : connection.ScpId,
            $"IP Server: connection to {connection.Host}:{connection.Port} removed (208 / 015 / 014) because {reason}.",
            isProblem: false,
            new { connection.ChannelId, connection.Host, connection.Port, Reason = reason, Outcome = "IpServerRemoved" });
        activity.OnIpServerRemoved(connection.ScpNumber);

        // The detach may not be reported as a comm status: the record must not stay "online", and the number must be
        // free for the next Add (same record readdressed, or another record).
        sessions.MarkOffline(connection.ScpNumber);
        provisioning.OnConnectionLost(connection.ScpNumber);
    }

    private void ReportProblem(IpServerTargetDto target, string message)
    {
        if (_reportedProblems.TryGetValue(target.ScpId, out var last) && last == message)
        {
            return;
        }

        _reportedProblems[target.ScpId] = message;
        LogNotConnected(logger, target.ScpNumber, message);
        activity.OnProvisioning(target.ScpNumber, target.Allocation is null ? null : target.ScpId, message, isProblem: true, new { target.Host, target.Port, Outcome = "IpServerNotConnected" });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "SCP {ScpNumber}: {Message}")]
    private static partial void LogNotConnected(ILogger logger, short scpNumber, string message);

    [LoggerMessage(Level = LogLevel.Error, Message = "Synchronising the IP Server connections with the database failed; retried in 10 s.")]
    private static partial void LogSyncFailed(ILogger logger, Exception exception);
}
