using System.Globalization;
using AccessControl.Application.Features.Scps.DTOs;

namespace AccessControl.Web.Features.Scps.Models;

/// <summary>One row of a command group: the command, the board it belongs to (for sub-headings) and whether it clears an object.</summary>
public sealed record CommandRow(ScpCompiledCommandDto Command, short? Sio, bool Clears);

/// <summary>
/// A run of consecutive commands of one HID command family, e.g. all 110 input commands. Groups follow the send order,
/// so the 109 board command appears twice: disabled before the points, enabled after the ACRs (SDK §5.15).
/// </summary>
public sealed record CommandGroup(
    string Anchor,
    string Title,
    short CommandNumber,
    string SdkReference,
    string Explanation,
    bool ShowSioHeadings,
    IReadOnlyList<CommandRow> Rows)
{
    public int ClearCount => Rows.Count(row => row.Clears);
}

/// <summary>
/// Groups the configuration commands by HID command family, as the SDK specification arranges them (section 06
/// hardware: 108 / 109 / 110 / 111 / 112; section 07 points: 113 / 114; section 08 access control: 115 / 308).
/// Everything is read from the HID string form ("110 0 &lt;scp&gt; &lt;sio&gt; …"), the same text the Gateway sends, so the
/// grouping never depends on the description wording.
/// </summary>
public static class ScpCommandGroups
{
    private sealed record Family(string Title, string SdkReference, string Explanation, bool ShowSioHeadings, int SioField);

    private static readonly Dictionary<short, Family> Families = new()
    {
        [108] = new("SIO communication drivers", "SDK §6.2 Driver configuration",
            "One channel per port in use: port 3 for the controller's built-in board, RS-485 ports 1 and 2 for X100 / X200 / X300 boards.",
            false, -1),
        [110] = new("Inputs", "SDK §6.5 Input point specification",
            "Every input of every board: contact type (normally open / closed, supervised) and debounce. Exit buttons use the shorter REX debounce.",
            true, 3),
        [111] = new("Relays", "SDK §6.6 Output point specification",
            "Every relay of every board: normal drive, no change while the board is offline.",
            true, 3),
        [112] = new("Card readers", "SDK §6.7 Reader specification",
            "Interface per reader slot: OSDP (address, speed, Secure Channel) or Wiegand (keypad). Slots that no longer have an OSDP reader are cleared first.",
            false, 3),
        [113] = new("Monitor points", "SDK §7.2 Monitor point configuration",
            "Inputs that report change-of-state events (alarm inputs, tamper, AC / battery fail). Door contacts and exit buttons are not here — their access point reports them. Unused numbers are unlinked first.",
            false, 4),
        [114] = new("Control points", "SDK §7.3 Control point configuration",
            "Relays the host can switch, with their pulse time. Door lock relays are not here — their access point drives them. Unused numbers are unlinked first.",
            false, 4),
        [115] = new("Access points (ACRs)", "SDK §8.2 Access control reader configuration",
            "Each access point: reader, lock relay, door contact, exit button, lock and held-open times, access mode. A door with an exit reader adds its paired exit ACR. Unused ACR numbers are cleared first.",
            false, -1),
        [308] = new("Access modes applied now", "SDK §8.8 ACR mode",
            "115 sets the mode used after a restart; 308 sets it now. Unused ACR numbers are disabled.",
            false, -1),
    };

    private static readonly Family BoardsDisabled = new("I/O boards — disabled while configuring", "SDK §6.3 SIO panel configuration",
        "Each board is defined (model, inputs, relays, readers, port, address) with communication off, so half-configured points raise no events. Boards removed since an earlier version are disabled for good.",
        false, 3);

    private static readonly Family BoardsEnabled = new("I/O boards — enabled", "SDK §6.3 SIO panel configuration",
        "Communication back on, now that every point, reader and access point of the board is configured (SDK §5.15).",
        false, 3);

    public static IReadOnlyList<CommandGroup> Build(IEnumerable<ScpCompiledCommandDto> commands)
    {
        var ordered = commands.OrderBy(command => command.Order).ToList();

        // Boards enabled at the end of the run; a board disabled earlier but never enabled is a removed board.
        var enabledSios = ordered.Where(command => command.CommandNumber == 109 && Field(command, 11) == 1)
            .Select(command => Field(command, 3)).ToHashSet();

        var groups = new List<CommandGroup>();
        var seen109 = 0;
        foreach (var run in Runs(ordered))
        {
            var number = run[0].CommandNumber;
            var family = number == 109
                ? (seen109++ == 0 ? BoardsDisabled : BoardsEnabled)
                : Families.GetValueOrDefault(number) ?? new Family($"Command {number}", string.Empty, string.Empty, false, -1);

            var rows = run.Select(command => new CommandRow(
                    command,
                    family.SioField >= 0 ? Field(command, family.SioField) : null,
                    Clears(command, enabledSios)))
                .ToList();

            groups.Add(new CommandGroup($"cmd-{number}-{groups.Count + 1}", family.Title, number, family.SdkReference,
                family.Explanation, family.ShowSioHeadings, rows));
        }

        return groups;
    }

    /// <summary>
    /// Commands that remove an object left by an earlier version (spec §3.7 rule 3a), recognised by their HID values:
    /// 109 disabled for a board that is never enabled · 112 LED mode 10 (clear OSDP) · 113 / 114 SIO −1 ·
    /// 115 reader SIO −1 (a real access point always has a reader) · 308 mode 1 (disabled; no door uses it).
    /// </summary>
    private static bool Clears(ScpCompiledCommandDto command, IReadOnlySet<short?> enabledSios) => command.CommandNumber switch
    {
        109 => Field(command, 11) == 0 && !enabledSios.Contains(Field(command, 3)),
        112 => Field(command, 7) == 10,
        113 or 114 => Field(command, 4) == -1,
        115 => Field(command, 6) == -1,
        308 => Field(command, 3) == 1,
        _ => false,
    };

    private static IEnumerable<List<ScpCompiledCommandDto>> Runs(IEnumerable<ScpCompiledCommandDto> commands)
    {
        List<ScpCompiledCommandDto>? run = null;
        foreach (var command in commands)
        {
            if (run is not null && run[0].CommandNumber != command.CommandNumber)
            {
                yield return run;
                run = null;
            }

            (run ??= []).Add(command);
        }

        if (run is not null)
        {
            yield return run;
        }
    }

    /// <summary>A numeric field of the HID string form (index 0 = command number); null when missing or not a number.</summary>
    private static short? Field(ScpCompiledCommandDto command, int index)
    {
        var parts = command.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return index < parts.Length && short.TryParse(parts[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }
}
