using AccessControl.Domain.Common.Results;
using AccessControl.Infrastructure.Aero.Commands;
using AccessControl.Infrastructure.Aero.Configuration;
using AccessControl.Infrastructure.Aero.Driver;

namespace AccessControl.Infrastructure.Aero.Sessions;

/// <summary>
/// OSDP Secure Channel linking (SDK §8.8 command 308 modes 29 / 30; HID sample 04_four_osdp_readers): the ACR enters
/// linking mode and pairs with the OSDP reader it reads, which then talks Secure Channel. The mode clears itself once
/// the reader is linked or the controller's linking time runs out. Posted to the session's driver ID.
/// </summary>
public sealed class ReaderLinkingCommands(AeroCommandWriter writer)
{
    /// <returns>The driver tag, or a failure when the driver refused to queue the command.</returns>
    public Result<int> Start(short driverScpId, short acrNumber) =>
        writer.Post(driverScpId, AeroCommand.AcrMode,
            HardwareConfigurationCommands.AcrMode(driverScpId, acrNumber, HardwareConfigurationCommands.AcrModeStartLinking));

    public Result<int> Abort(short driverScpId, short acrNumber) =>
        writer.Post(driverScpId, AeroCommand.AcrMode,
            HardwareConfigurationCommands.AcrMode(driverScpId, acrNumber, HardwareConfigurationCommands.AcrModeAbortLinking));
}
