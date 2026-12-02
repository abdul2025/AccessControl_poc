using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Domain.Catalog;

/// <summary>A reader as the terminal rules see it: slot number on its SIO and interface settings.</summary>
public sealed record ReaderTerminalUse(short Number, string Name, ReaderInterface Interface, short OsdpAddress, OsdpBaudRate OsdpBaudRate);

/// <summary>
/// Which physical terminal a reader slot uses, and the rules for sharing one. Slots 0 … ReaderPorts-1 are the board's
/// READER 1 / READER 2 terminals; slots ReaderPorts … ReaderSlots-1 are a second OSDP device on the same terminals
/// (HID sample 04_four_osdp_readers: readers 0 / 2 on port 1, 1 / 3 on port 2; spec open item 14). A terminal is one
/// RS-485 line in OSDP mode or one Wiegand interface, so:
/// <list type="bullet">
/// <item>a second device on a terminal must be OSDP;</item>
/// <item>a Wiegand reader needs its terminal to itself;</item>
/// <item>OSDP readers sharing a terminal need different addresses and the same speed.</item>
/// </list>
/// </summary>
public static class ReaderTerminals
{
    /// <summary>Zero-based terminal (0 = READER 1) of a reader slot.</summary>
    public static int TerminalOf(short readerNumber, int readerPorts) => readerPorts <= 0 ? readerNumber : readerNumber % readerPorts;

    /// <summary>True for slots that are the second OSDP device on a terminal.</summary>
    public static bool IsSecondDevice(short readerNumber, int readerPorts) => readerPorts > 0 && readerNumber >= readerPorts;

    /// <summary>
    /// Checks one reader against the other readers on the same SIO. Returns <c>null</c> when the placement is valid,
    /// otherwise a message for the user.
    /// </summary>
    public static string? Check(ReaderTerminalUse reader, IEnumerable<ReaderTerminalUse> otherReadersOnSio, int readerPorts)
    {
        var terminal = TerminalOf(reader.Number, readerPorts);
        var terminalLabel = $"READER {terminal + 1}";

        if (IsSecondDevice(reader.Number, readerPorts) && reader.Interface != ReaderInterface.Osdp)
        {
            return $"Reader {reader.Number} is the second device on the {terminalLabel} terminal, which only OSDP supports. Use reader {terminal} for a Wiegand reader.";
        }

        foreach (var other in otherReadersOnSio.Where(other => TerminalOf(other.Number, readerPorts) == terminal))
        {
            if (reader.Interface == ReaderInterface.Wiegand || other.Interface == ReaderInterface.Wiegand)
            {
                return $"{other.Name} (reader {other.Number}) already uses the {terminalLabel} terminal. A Wiegand reader needs the terminal to itself.";
            }

            if (other.OsdpAddress == reader.OsdpAddress)
            {
                return $"{other.Name} (reader {other.Number}) on the {terminalLabel} terminal already uses OSDP address {reader.OsdpAddress}. Readers on one terminal need different addresses.";
            }

            if (other.OsdpBaudRate != reader.OsdpBaudRate)
            {
                return $"{other.Name} (reader {other.Number}) on the {terminalLabel} terminal runs at a different OSDP speed. Readers on one terminal share one RS-485 line and need the same speed.";
            }
        }

        return null;
    }
}
