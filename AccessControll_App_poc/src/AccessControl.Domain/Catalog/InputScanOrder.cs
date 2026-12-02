namespace AccessControl.Domain.Catalog;

/// <summary>The order in which an SIO processes its inputs (command 109 <c>flags</c>).</summary>
public enum InputScanOrder
{
    /// <summary>Low input number first — the SDK default.</summary>
    Normal = 1,

    /// <summary>High input number first: 109 <c>flags</c> 0x20.</summary>
    Reversed = 2,

    /// <summary>Doors on the board need opposite orders; the board keeps <see cref="Normal"/> and the review warns.</summary>
    Conflict = 3,
}

/// <summary>
/// SDK §6.3.1: an SIO processes inputs from low to high number, so when the exit button (REX) is wired to a higher input
/// than the door contact and both change together, the door opening is seen before the REX and reported as forced open.
/// Setting 109 <c>flags</c> 0x20 reverses the order. HID's own typical wiring (contact on IN 1, exit button on IN 2) is
/// exactly this case. Used by the command compiler and by the workspace review checks, so both decide alike.
/// </summary>
public static class InputScanOrders
{
    /// <summary>Command 109 <c>flags</c> value that reverses the input processing order.</summary>
    public const short ReverseFlag = 0x20;

    /// <param name="doorInputs">
    /// Per door that has both its contact and its exit button on this SIO: the two input numbers.
    /// </param>
    public static InputScanOrder Decide(IEnumerable<(short Contact, short ExitButton)> doorInputs)
    {
        var needsReversed = false;
        var needsNormal = false;
        foreach (var (contact, exitButton) in doorInputs)
        {
            needsReversed |= exitButton > contact;
            needsNormal |= exitButton < contact;
        }

        return (needsReversed, needsNormal) switch
        {
            (true, true) => InputScanOrder.Conflict,
            (true, false) => InputScanOrder.Reversed,
            _ => InputScanOrder.Normal,
        };
    }

    public static short FlagsFor(InputScanOrder order) => order == InputScanOrder.Reversed ? ReverseFlag : (short)0;
}
