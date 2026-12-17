using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Infrastructure.Aero.Commands;
using AccessControl.Infrastructure.Aero.Driver;
using HID.Aero.ScpdNet.Wrapper;
using Microsoft.Extensions.Logging;

namespace AccessControl.Infrastructure.Aero.Sessions;

/// <summary>
/// Posts the connection commands for a controller the Gateway decided to accept (spec §5.3). Every command goes to the
/// session's driver ID — the SCP ID the driver gave this connection — which equals the record's SCP number once 318
/// has been applied, but not before. The decision (known serial, rejected, …) is made by the Gateway from the database.
/// </summary>
public sealed partial class ControllerAcceptance(AeroCommandWriter writer, ILogger<ControllerAcceptance> logger)
{
    /// <summary>
    /// 1107 → 1105 → 1116 → 302 with the controller record's own allocation and GMT offset. 1107 must reach the
    /// controller within the driver's provisioning time (~15 s) or it is detached; 1105 must follow 1107.
    /// </summary>
    /// <returns>False when the driver refused to queue one of them (the sequence stops there).</returns>
    public bool Accept(short driverScpId, SnapshotAllocation allocation)
    {
        (AeroCommand Command, IConfigCommand Payload)[] sequence =
        [
            (AeroCommand.ScpDeviceSpecification,
                ControllerSessionCommands.DeviceSpecification(driverScpId, allocation.Transactions, allocation.GmtOffsetSeconds)),
            (AeroCommand.AccessDatabaseSpecification,
                ControllerSessionCommands.AccessDatabaseSpecification(driverScpId, allocation.Cards, allocation.AccessLevelsPerCard, allocation.EffectivePinDigits)),
            (AeroCommand.DaylightSavingTimeConfiguration, ControllerSessionCommands.NoDaylightSaving(driverScpId)),
            (AeroCommand.TimeSet, ControllerSessionCommands.TimeSet(driverScpId)),
        ];

        return PostAll(driverScpId, sequence);
    }

    /// <summary>318: store <paramref name="scpNumber"/> in the controller so later connections get that ID.</summary>
    public bool ProgramScpId(short driverScpId, short scpNumber) =>
        PostAll(driverScpId, [(AeroCommand.SetScpId, ControllerSessionCommands.SetScpId(driverScpId, scpNumber))]);

    /// <summary>
    /// 302 on its own: re-synchronises the controller clock to the host's UTC time while it stays connected (spec §6.2:
    /// on every connect and daily). 1116 is needed only before the first 302 of a connection, which <see cref="Accept"/> sent.
    /// </summary>
    public bool SyncClock(short driverScpId) =>
        PostAll(driverScpId, [(AeroCommand.TimeSet, ControllerSessionCommands.TimeSet(driverScpId))]);

    /// <summary>303 −2: transaction reporting is always off after an IP Client connect; resume from the last reported one.</summary>
    public bool EnableTransactionReporting(short driverScpId) =>
        PostAll(driverScpId, [(AeroCommand.SetTransactionLogIndex, ControllerSessionCommands.EnableTransactionReporting(driverScpId))]);

    private bool PostAll(short driverScpId, IEnumerable<(AeroCommand Command, IConfigCommand Payload)> sequence)
    {
        foreach (var (command, payload) in sequence)
        {
            var posted = writer.Post(driverScpId, command, payload);
            if (posted.IsFailure)
            {
                // Later commands depend on earlier ones (1105 must follow 1107), so stop at the first failure.
                LogPostFailed(logger, driverScpId, command.Describe(), posted.ErrorMessage!);
                return false;
            }

            LogPosted(logger, driverScpId, command.Describe(), posted.Value);
        }

        return true;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {ScpNumber}: posted {Command} (tag {Tag}).")]
    private static partial void LogPosted(ILogger logger, int scpNumber, string command, int tag);

    [LoggerMessage(Level = LogLevel.Error, Message = "SCP {ScpNumber}: {Command} could not be posted — sequence stopped. {Reason}")]
    private static partial void LogPostFailed(ILogger logger, int scpNumber, string command, string reason);
}
