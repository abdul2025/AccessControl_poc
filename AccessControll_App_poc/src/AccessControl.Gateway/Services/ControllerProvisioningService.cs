using AccessControl.Application.Features.ScpProvisioning.DTOs;
using AccessControl.Application.Features.ScpProvisioning.Interfaces;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;
using AccessControl.Infrastructure.Aero.Driver;
using AccessControl.Infrastructure.Aero.Messages;
using AccessControl.Infrastructure.Aero.Sessions;

namespace AccessControl.Gateway.Services;

/// <summary>
/// Decides what happens to a controller that called in (spec §5.0, §3.7 rule 4; milestone 4a) and replaces the
/// temporary auto-accept:
/// <list type="bullet">
/// <item>unknown serial → listed under Available controllers, <b>not</b> accepted (the driver drops it after ~15 s and
/// it calls back);</item>
/// <item>rejected → ignored;</item>
/// <item>known serial → accepted with that record's allocation (1107 → 1105 → 1116 → 302), connection state recorded,
/// 318 when the SCP ID stored in the controller differs from the record; then the apply engine
/// (<see cref="ConfigurationApplyService"/>) verifies / downloads the configuration and sends 303.</item>
/// </list>
/// An available IP Server controller (connected by address, no record yet) only has its ID report stored and is then
/// disconnected. Runs on its own task per ID report, so the driver's reply loop never waits for the database.
/// </summary>
internal sealed partial class ControllerProvisioningService(
    IServiceScopeFactory scopeFactory,
    ControllerAcceptance acceptance,
    IpServerConnections ipServers,
    ControllerSessionTracker sessions,
    ConfigurationApplyService configurationApply,
    ActivityRecorder activity,
    IHostApplicationLifetime lifetime,
    ILogger<ControllerProvisioningService> logger)
{
    public void OnIdReport(IdReportReply report) => Run(token => HandleIdReportAsync(report, token));

    public void OnConnectionLost(int driverScpId) => Run(token => HandleConnectionLostAsync(driverScpId, token));

    /// <summary>An available IP Server controller did not answer; shown on its row while the driver keeps retrying.</summary>
    public void OnNoAnswer(int driverScpId, string reason)
    {
        if (ipServers.FindByScpNumber(driverScpId) is { IsIdentityOnly: true } connection)
        {
            Run(async token =>
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IScpProvisioningService>()
                    .RecordPendingNoAnswerAsync(connection.ScpId, reason, token);
            });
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
                LogFailed(logger, exception);
            activity.OnDriverLifecycle($"Handling a controller connection failed: {exception.GetType().Name}. See the Gateway log.", isProblem: true);
            }
        }, stopping);
    }

    private async Task HandleIdReportAsync(IdReportReply report, CancellationToken cancellationToken)
    {
        var driverScpId = (short)report.ScpNumber;
        var identity = new ControllerIdentity(
            report.DeviceId,
            AeroCodes.DeviceName(report.DeviceId),
            report.FirmwareVersion,
            report.MacAddress,
            report.ProgrammedScpId,
            report.ScpNumber,
            report.DeviceVersion,
            report.DipSwitchesAtPowerUp,
            report.DipSwitchesCurrent,
            report.TlsStatus,
            report.CardCapacity,
            report.CardsStored,
            (report.ControllerClockUtc - report.ReceivedAtUtc).TotalSeconds);

        await using var scope = scopeFactory.CreateAsyncScope();
        var provisioning = scope.ServiceProvider.GetRequiredService<IScpProvisioningService>();

        // IP Server: the Gateway created this SCP (1013) for one record, so the record is known; only the serial is checked.
        if (ipServers.FindByScpNumber(report.ScpNumber) is { } ipServer)
        {
            if (ipServer.IsIdentityOnly)
            {
                await HandleAvailableIpServerAsync(report, identity, ipServer, provisioning, cancellationToken);
                return;
            }

            await HandleIpServerIdReportAsync(report, identity, ipServer, provisioning, cancellationToken);
            return;
        }

        var result = await provisioning.IdentifyAsync(report.SerialNumber, identity, cancellationToken);

        switch (result.Outcome)
        {
            case IdentifyOutcome.Unknown:
                LogAvailable(logger, report.ScpNumber, report.SerialNumber, identity.DeviceName, report.FirmwareVersion, report.MacAddress);
                activity.OnProvisioning(report.ScpNumber, null,
                    $"Serial {report.SerialNumber} ({identity.DeviceName}, firmware {report.FirmwareVersion}) is not linked to a controller record: listed under Available controllers, not accepted.",
                    isProblem: false, new { report.SerialNumber, Outcome = "Available" });
                return;

            case IdentifyOutcome.Rejected:
                LogRejected(logger, report.ScpNumber, report.SerialNumber);
                activity.OnProvisioning(report.ScpNumber, null,
                    $"Serial {report.SerialNumber} was rejected by a user: ignored.", isProblem: false, new { report.SerialNumber, Outcome = "Rejected" });
                return;

            case IdentifyOutcome.WrongConnectionMode:
                LogWrongMode(logger, report.ScpNumber, report.SerialNumber, result.Match!.ScpNumber, result.Match.Name);
                activity.OnProvisioning(report.ScpNumber, result.Match.ScpId,
                    $"Serial {report.SerialNumber} belongs to SCP {result.Match.ScpNumber} '{result.Match.Name}', an IP Server record: not accepted. Fix the controller's Host Comm setting or the record's connection mode.",
                    isProblem: true, new { report.SerialNumber, Outcome = "WrongConnectionMode" });
                return;
        }

        var match = result.Match!;
        if (!await AcceptAsync(report, identity, match, provisioning, cancellationToken))
        {
            return;
        }

        if (report.ProgrammedScpId != match.ScpNumber)
        {
            // First connection after linking (factory ID 1, or another number): store ours in the controller.
            // Whether the driver uses it only after a reconnect is open item 12 — the session continues meanwhile.
            LogProgrammingScpId(logger, report.ScpNumber, report.ProgrammedScpId, match.ScpNumber);
            acceptance.ProgramScpId(driverScpId, match.ScpNumber);
            activity.OnProvisioning(report.ScpNumber, match.ScpId,
                $"The controller stores SCP ID {report.ProgrammedScpId}; 318 posted to store {match.ScpNumber} (used from its next connection).",
                isProblem: false, new { report.ProgrammedScpId, match.ScpNumber });
        }
        else if (report.ScpNumber != match.ScpNumber)
        {
            LogRunningUnderOtherId(logger, report.ScpNumber, match.ScpNumber);
        }

        // Verify / download the published configuration, then 303 (milestone 4c).
        configurationApply.OnAccepted(driverScpId, match.ScpId, match.ScpNumber);
    }

    /// <summary>
    /// An available IP Server controller answered: store its identity and disconnect, so it is not held by a Gateway
    /// that does not manage it yet. When storing fails the row still waits, and the next sync connects again.
    /// </summary>
    private async Task HandleAvailableIpServerAsync(
        IdReportReply report,
        ControllerIdentity identity,
        IpServerConnection connection,
        IScpProvisioningService provisioning,
        CancellationToken cancellationToken)
    {
        try
        {
            var answered = await provisioning.RecordPendingAnsweredAsync(
                connection.ScpId, report.SerialNumber, connection.Host, connection.Port, identity, cancellationToken);
            if (!answered.IsListed)
            {
                return;
            }

            activity.OnProvisioning(report.ScpNumber, null,
                $"Available controllers: serial {report.SerialNumber} ({identity.DeviceName}, firmware {report.FirmwareVersion}) answered at {connection.Host}:{connection.Port}; "
                + (answered.Linked is { } linked
                    ? $"it already belongs to SCP {linked.ScpNumber} '{linked.Name}'."
                    : "a controller can now be created from it. Disconnected again, nothing configured."),
                isProblem: false, new { report.SerialNumber, connection.Host, connection.Port, Outcome = "IpServerIdentified" });
        }
        finally
        {
            ipServers.Disconnect(connection.ScpId);
            sessions.MarkOffline(connection.ScpNumber);
        }
    }

    /// <summary>
    /// IP Server (step 4e): the driver ID is the record's number, so no lookup by serial and no 318 (the host chooses the
    /// SCP ID in 1013). The serial must be the record's, or the one reported at the first acceptance.
    /// </summary>
    private async Task HandleIpServerIdReportAsync(
        IdReportReply report,
        ControllerIdentity identity,
        IpServerConnection connection,
        IScpProvisioningService provisioning,
        CancellationToken cancellationToken)
    {
        var result = await provisioning.IdentifyIpServerAsync(connection.ScpId, report.SerialNumber, cancellationToken);
        switch (result.Outcome)
        {
            case IdentifyOutcome.Unknown:
                // Deleted or switched to IP Client a moment ago: IpServerConnectionService removes the connection next.
                activity.OnProvisioning(report.ScpNumber, connection.ScpId,
                    $"IP Server: serial {report.SerialNumber} answered at {connection.Host}:{connection.Port}, but SCP {connection.ScpNumber} is no longer an IP Server record: not accepted.",
                    isProblem: true, new { report.SerialNumber, Outcome = "IpServerRecordGone" });
                return;

            case IdentifyOutcome.SerialMismatch:
                LogSerialMismatch(logger, report.ScpNumber, connection.Host, report.SerialNumber, result.ExpectedSerialNumber);
                activity.OnProvisioning(report.ScpNumber, connection.ScpId,
                    $"IP Server: the controller at {connection.Host}:{connection.Port} reports serial {report.SerialNumber}, but SCP {connection.ScpNumber} '{connection.Name}' is serial {result.ExpectedSerialNumber}: not accepted, nothing configured. Check the record's address.",
                    isProblem: true, new { report.SerialNumber, Expected = result.ExpectedSerialNumber, Outcome = "SerialMismatch" });
                return;
        }

        var match = result.Match!;
        if (await AcceptAsync(report, identity, match, provisioning, cancellationToken))
        {
            configurationApply.OnAccepted((short)report.ScpNumber, match.ScpId, match.ScpNumber);
        }
    }

    /// <summary>1107 → 1105 → 1116 → 302 and the connection state; false when the commands could not be posted.</summary>
    private async Task<bool> AcceptAsync(
        IdReportReply report,
        ControllerIdentity identity,
        ScpMatchDto match,
        IScpProvisioningService provisioning,
        CancellationToken cancellationToken)
    {
        LogAccepting(logger, report.ScpNumber, report.SerialNumber, match.ScpNumber, match.Name);

        // Before the first command is posted, so its command status (and every later transaction) is attributed.
        activity.OnAccepted(report.ScpNumber, match.ScpId, match.ScpNumber);
        if (!acceptance.Accept((short)report.ScpNumber, match.Allocation))
        {
            activity.OnProvisioning(report.ScpNumber, match.ScpId,
                $"Serial {report.SerialNumber} is SCP {match.ScpNumber} '{match.Name}', but the acceptance commands (1107 / 1105 / 1116 / 302) could not be posted.",
                isProblem: true, new { report.SerialNumber, Outcome = "AcceptFailed" });
            return false;
        }

        activity.OnProvisioning(report.ScpNumber, match.ScpId,
            $"Serial {report.SerialNumber} is SCP {match.ScpNumber} '{match.Name}' ({ModeLabel(match.ConnectionMode)}): accepted (1107 / 1105 / 1116 / 302 posted).",
            isProblem: false, new { report.SerialNumber, Outcome = "Accepted", match.ScpNumber, match.Name, match.ConnectionMode });

        await provisioning.RecordConnectedAsync(match.ScpId, report.SerialNumber, identity, cancellationToken);
        return true;
    }

    private static string ModeLabel(ConnectionMode mode) => mode == ConnectionMode.IpServer ? "IP Server" : "IP Client";

    private async Task HandleConnectionLostAsync(int driverScpId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var provisioning = scope.ServiceProvider.GetRequiredService<IScpProvisioningService>();
        if (await provisioning.RecordOfflineAsync(driverScpId, cancellationToken))
        {
            LogOffline(logger, driverScpId);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "SCP {DriverScpId}: serial {SerialNumber} ({Device}, firmware {Firmware}, MAC {Mac}) is not linked to any controller — listed under Available controllers, not accepted.")]
    private static partial void LogAvailable(ILogger logger, int driverScpId, int serialNumber, string device, string firmware, string mac);

    [LoggerMessage(Level = LogLevel.Debug, Message = "SCP {DriverScpId}: serial {SerialNumber} was rejected by a user — ignored.")]
    private static partial void LogRejected(ILogger logger, int driverScpId, int serialNumber);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "SCP {DriverScpId}: serial {SerialNumber} belongs to SCP {ScpNumber} '{Name}', which is an IP Server controller — not accepted. Fix the controller's Host Comm setting or the record's connection mode.")]
    private static partial void LogWrongMode(ILogger logger, int driverScpId, int serialNumber, short scpNumber, string name);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "SCP {DriverScpId}: the IP Server controller at {Host} reports serial {SerialNumber}, expected {ExpectedSerial} — not accepted.")]
    private static partial void LogSerialMismatch(ILogger logger, int driverScpId, string host, int serialNumber, int? expectedSerial);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {DriverScpId}: serial {SerialNumber} is SCP {ScpNumber} '{Name}' — accepting.")]
    private static partial void LogAccepting(ILogger logger, int driverScpId, int serialNumber, short scpNumber, string name);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "SCP {DriverScpId}: the controller stores SCP ID {StoredScpId}; programming {ScpNumber} with 318 (used from its next connection).")]
    private static partial void LogProgrammingScpId(ILogger logger, int driverScpId, int storedScpId, short scpNumber);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "SCP {DriverScpId}: running under this driver ID because SCP ID {ScpNumber} is in use by another connection.")]
    private static partial void LogRunningUnderOtherId(ILogger logger, int driverScpId, short scpNumber);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {DriverScpId}: connection lost — marked offline.")]
    private static partial void LogOffline(ILogger logger, int driverScpId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Controller provisioning failed.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
