using AccessControl.Infrastructure.Aero.Commands;
using AccessControl.Infrastructure.Aero.Driver;
using Microsoft.Extensions.Logging;

namespace AccessControl.Infrastructure.Aero.Sessions;

/// <summary>
/// Asks a connected controller for the live state of its SIOs (404: board online, inputs, relays, readers) and ACRs
/// (407: door mode, contact, forced / held open). Replies arrive through the message pump as
/// <see cref="Messages.SioStatusReply"/> / <see cref="Messages.AcrStatusReply"/>.
/// </summary>
public sealed partial class HardwareStatusRequests(AeroCommandWriter writer, ILogger<HardwareStatusRequests> logger)
{
    /// <summary>Change-of-state transaction types that make a fresh status worth asking for (spec §8.2).</summary>
    public static bool ChangesHardwareState(int transactionType) => transactionType is TypeSioComm or TypeCoS or TypeCoSDoor;

    private const int TypeSioComm = 2;
    private const int TypeCoS = 7;
    private const int TypeCoSDoor = 9;

    /// <returns>False when the driver refused to queue a request (e.g. the controller just went offline).</returns>
    public bool Request(short driverScpId, int sioCount, int acrCount)
    {
        if (sioCount > 0 && !Post(driverScpId, AeroCommand.SioStatusRequest, StatusRequestCommands.SioStatus(driverScpId, 0, (short)sioCount)))
        {
            return false;
        }

        return acrCount <= 0 || Post(driverScpId, AeroCommand.AcrStatusRequest, StatusRequestCommands.AcrStatus(driverScpId, 0, (short)acrCount));
    }

    private bool Post(short driverScpId, AeroCommand command, HID.Aero.ScpdNet.Wrapper.IConfigCommand payload)
    {
        var posted = writer.Post(driverScpId, command, payload);
        if (posted.IsFailure)
        {
            LogPostFailed(logger, driverScpId, command.Describe(), posted.ErrorMessage!);
            return false;
        }

        LogPosted(logger, driverScpId, command.Describe(), posted.Value);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "SCP {ScpNumber}: posted {Command} (tag {Tag}).")]
    private static partial void LogPosted(ILogger logger, int scpNumber, string command, int tag);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SCP {ScpNumber}: {Command} could not be posted. {Reason}")]
    private static partial void LogPostFailed(ILogger logger, int scpNumber, string command, string reason);
}
