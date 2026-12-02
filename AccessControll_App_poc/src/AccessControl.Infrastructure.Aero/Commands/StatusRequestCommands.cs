using HID.Aero.ScpdNet.Wrapper;

namespace AccessControl.Infrastructure.Aero.Commands;

/// <summary>
/// Status requests (SDK Specification §11.16 command 404, §11.19 command 407). A request for many SIOs / ACRs is
/// answered with several replies (about 3 SIOs per reply for 404); each reply is handled on its own.
/// </summary>
internal static class StatusRequestCommands
{
    public static CC_SIOSRQ SioStatus(short scpNumber, short first, short count) =>
        new() { scp_number = scpNumber, first = first, count = count };

    public static CC_ACRSRQ AcrStatus(short scpNumber, short first, short count) =>
        new() { scp_number = scpNumber, first = first, count = count };
}
