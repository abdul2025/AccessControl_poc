using AccessControl.Application.Features.ScpProvisioning.DTOs;
using AccessControl.Application.Features.ScpProvisioning.Interfaces;
using AccessControl.Domain.Entities;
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
/// Runs on its own task per ID report, so the driver's reply loop never waits for the database.
/// </summary>
internal sealed partial class ControllerProvisioningService(
    IServiceScopeFactory scopeFactory,
    ControllerAcceptance acceptance,
    ConfigurationApplyService configurationApply,
    ActivityRecorder activity,
    IHostApplicationLifetime lifetime,
    ILogger<ControllerProvisioningService> logger)
{
    public void OnIdReport(IdReportReply report) => Run(token => HandleIdReportAsync(report, token));

    public void OnConnectionLost(int driverScpId) => Run(token => HandleConnectionLostAsync(driverScpId, token));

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
        LogAccepting(logger, report.ScpNumber, report.SerialNumber, match.ScpNumber, match.Name);

        // Before the first command is posted, so its command status (and every later transaction) is attributed.
        activity.OnAccepted(report.ScpNumber, match.ScpId, match.ScpNumber);
        if (!acceptance.Accept(driverScpId, match.Allocation))
        {
            activity.OnProvisioning(report.ScpNumber, match.ScpId,
                $"Serial {report.SerialNumber} is SCP {match.ScpNumber} '{match.Name}', but the acceptance commands (1107 / 1105 / 1116 / 302) could not be posted.",
                isProblem: true, new { report.SerialNumber, Outcome = "AcceptFailed" });
            return;
        }

        activity.OnProvisioning(report.ScpNumber, match.ScpId,
            $"Serial {report.SerialNumber} is SCP {match.ScpNumber} '{match.Name}': accepted (1107 / 1105 / 1116 / 302 posted).",
            isProblem: false, new { report.SerialNumber, Outcome = "Accepted", match.ScpNumber, match.Name });

        await provisioning.RecordConnectedAsync(match.ScpId, identity, cancellationToken);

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
