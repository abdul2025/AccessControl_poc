using AccessControl.Application.Features.Scps.DTOs;

namespace AccessControl.Application.Features.Scps;

/// <summary>
/// Compares the draft with the last published snapshot, item by item, keyed by hardware position (SIO number, point
/// number, reader position, door number) — the same keys the published snapshot uses.
/// </summary>
public static class ScpDraftDiff
{
    public static IReadOnlyList<ScpChangeDto> Compare(ScpConfigurationSnapshot? published, ScpConfigurationSnapshot draft)
    {
        var changes = new List<ScpChangeDto>();
        if (published is null)
        {
            changes.Add(new(ChangeKind.Added, "controller",
                $"First version: {draft.Sios.Count} board(s), {draft.Readers.Count} reader(s), {draft.Doors.Count} access point(s), {draft.EffectiveCardFormats.Count} card format(s)."));
            return changes;
        }

        Compare(changes, "boards", published.Sios, draft.Sios, sio => sio.Number,
            sio => $"SIO {sio.Number} · {sio.Name} ({sio.Model}, {sio.Port}{(sio.Port == Domain.Enums.Scps.SioPort.Internal ? string.Empty : $", address {sio.Address}")})",
            (before, after) => before.Name == after.Name && before.Model == after.Model && before.Port == after.Port && before.Address == after.Address
                ? null
                : $"SIO {after.Number}: {Describe(before.Name, after.Name, "name")}{(before.Address != after.Address ? $" address {before.Address} → {after.Address}" : string.Empty)}");

        foreach (var sio in draft.Sios)
        {
            if (published.Sios.FirstOrDefault(item => item.Number == sio.Number) is not { } before)
            {
                continue;
            }

            Compare(changes, "inputs", before.Inputs, sio.Inputs, input => input.Number,
                input => $"SIO {sio.Number} input {input.Number} · {input.Name}",
                (old, now) => old == now ? null : $"SIO {sio.Number} input {now.Number} · {now.Name}: {InputDelta(old, now)}");

            Compare(changes, "relays", before.Outputs, sio.Outputs, output => output.Number,
                output => $"SIO {sio.Number} relay {output.Number} · {output.Name}",
                (old, now) => old == now ? null
                    : $"SIO {sio.Number} relay {now.Number} · {now.Name}: {Join(Describe(old.Name, now.Name, "name"), old.PulseSeconds != now.PulseSeconds ? $"pulse {old.PulseSeconds} s → {now.PulseSeconds} s" : null)}");
        }

        Compare(changes, "readers", published.Readers, draft.Readers, reader => (reader.Sio, reader.Number),
            reader => $"{reader.Name} (SIO {reader.Sio}, {ScpWorkspaceBuilder.ReaderTerminal(reader.Number)})",
            (old, now) => old == now ? null : $"{now.Name} (SIO {now.Sio}, {ScpWorkspaceBuilder.ReaderTerminal(now.Number)}): {ReaderDelta(old, now)}");

        Compare(changes, "doors", published.Doors, draft.Doors, door => door.Number,
            door => $"Access point {door.Number} · {door.Name}",
            (old, now) => old == now ? null : $"Access point {now.Number} · {now.Name}: {DoorDelta(old, now)}");

        // System-wide: a format added, changed or removed under Card formats shows up on every controller.
        Compare(changes, "card formats", published.EffectiveCardFormats, draft.EffectiveCardFormats, format => format.Number,
            format => $"Card format {format.Number} · {format.Name} ({format.Bits} bits)",
            (old, now) => old == now ? null : $"Card format {now.Number} · {now.Name}: {CardFormatDelta(old, now)}");

        return changes;
    }

    private static void Compare<TItem, TKey>(
        List<ScpChangeDto> changes,
        string area,
        IReadOnlyList<TItem> before,
        IReadOnlyList<TItem> after,
        Func<TItem, TKey> key,
        Func<TItem, string> describe,
        Func<TItem, TItem, string?> changed)
        where TKey : notnull
    {
        var old = before.ToDictionary(key);
        var now = after.ToDictionary(key);

        foreach (var item in after.Where(item => !old.ContainsKey(key(item))))
        {
            changes.Add(new(ChangeKind.Added, area, describe(item)));
        }

        foreach (var item in after.Where(item => old.ContainsKey(key(item))))
        {
            if (changed(old[key(item)], item) is { } text)
            {
                changes.Add(new(ChangeKind.Changed, area, text));
            }
        }

        foreach (var item in before.Where(item => !now.ContainsKey(key(item))))
        {
            changes.Add(new(ChangeKind.Removed, area, describe(item)));
        }
    }

    private static string? Describe(string before, string after, string what) =>
        before == after ? null : $"{what} '{before}' → '{after}'";

    private static string Join(params string?[] parts) =>
        string.Join("; ", parts.Where(part => !string.IsNullOrEmpty(part)));

    private static string InputDelta(SnapshotInput old, SnapshotInput now) => Join(
        Describe(old.Name, now.Name, "name"),
        old.Contact != now.Contact ? $"contact {old.Contact} → {now.Contact}" : null,
        old.Supervised != now.Supervised ? (now.Supervised ? "now supervised" : "no longer supervised") : null,
        old.Monitored != now.Monitored ? (now.Monitored ? "now monitored" : "no longer monitored") : null);

    private static string ReaderDelta(SnapshotReader old, SnapshotReader now) => Join(
        Describe(old.Name, now.Name, "name"),
        old.Model != now.Model ? $"model {old.Model} → {now.Model}" : null,
        old.Interface != now.Interface ? $"interface {old.Interface} → {now.Interface}" : null,
        old.OsdpAddress != now.OsdpAddress ? $"OSDP address {old.OsdpAddress} → {now.OsdpAddress}" : null,
        old.OsdpBaudRate != now.OsdpBaudRate ? $"baud {old.OsdpBaudRate} → {now.OsdpBaudRate}" : null,
        old.SecureChannel != now.SecureChannel ? (now.SecureChannel ? "Secure Channel on" : "Secure Channel off") : null,
        old.HasKeypad != now.HasKeypad ? (now.HasKeypad ? "keypad on" : "keypad off") : null);

    private static string CardFormatDelta(SnapshotCardFormat old, SnapshotCardFormat now) => Join(
        Describe(old.Name, now.Name, "name"),
        old.FacilityCode != now.FacilityCode ? $"facility code {FacilityText(old.FacilityCode)} → {FacilityText(now.FacilityCode)}" : null,
        old.Offset != now.Offset ? $"offset {old.Offset} → {now.Offset}" : null,
        old.Flags != now.Flags ? $"flags {old.Flags} → {now.Flags}" : null,
        old with { Name = now.Name, FacilityCode = now.FacilityCode, Offset = now.Offset, Flags = now.Flags } != now ? "bit layout changed" : null);

    private static string FacilityText(int facilityCode) => facilityCode < 0 ? "not checked" : facilityCode.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string DoorDelta(SnapshotDoor old, SnapshotDoor now) => Join(
        Describe(old.Name, now.Name, "name"),
        old.EntryReader != now.EntryReader ? "entry reader changed" : null,
        old.ExitReader != now.ExitReader ? "exit reader changed" : null,
        old.Lock != now.Lock ? "lock relay changed" : null,
        old.DoorContact != now.DoorContact ? "door contact changed" : null,
        old.ExitButton != now.ExitButton ? "exit button changed" : null,
        old.StrikeMinSeconds != now.StrikeMinSeconds || old.StrikeMaxSeconds != now.StrikeMaxSeconds
            ? $"unlock time {old.StrikeMinSeconds}-{old.StrikeMaxSeconds} s → {now.StrikeMinSeconds}-{now.StrikeMaxSeconds} s" : null,
        old.HeldOpenSeconds != now.HeldOpenSeconds ? $"held-open alarm {old.HeldOpenSeconds} s → {now.HeldOpenSeconds} s" : null,
        old.AccessMode != now.AccessMode ? $"mode {old.AccessMode} → {now.AccessMode}" : null,
        old.ExitReader is not null && now.ExitReader is not null && old.EffectiveExitAccessMode != now.EffectiveExitAccessMode
            ? $"exit reader mode {old.EffectiveExitAccessMode} → {now.EffectiveExitAccessMode}" : null);
}
