using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.Scps;

/// <summary>
/// Builds the hardware workspace from the controller's draft (pure code): terminal labels from the model catalog,
/// point roles with the compiler's rules (<see cref="PointRoles"/>), checks, and the live state rows interpreted with
/// <see cref="HardwareStatusText"/>.
/// </summary>
public static class ScpWorkspaceBuilder
{
    /// <summary>Access points get a colour (0-5) by their position in number order, shared by the map, board terminals and list.</summary>
    private const int DoorColours = 6;

    public static ScpWorkspaceDto Build(ScpDto scp, IReadOnlyList<ScpChangeDto> changes, IReadOnlyList<HardwareStateDto> states)
    {
        var state = states.ToDictionary(row => (row.Kind, row.Sio, row.Number));
        ElementStatusDto? StateOf(HardwareElementKind kind, short sio, short number, Func<HardwareStateDto, ElementStatusDto> read) =>
            state.TryGetValue((kind, sio, number), out var row) ? read(row) : null;

        var colourOf = scp.Doors.OrderBy(door => door.Number).Select((door, position) => (door.Id, position % DoorColours))
            .ToDictionary(pair => pair.Id, pair => pair.Item2);

        // Which door uses which point / reader.
        var doorRefs = new Dictionary<Guid, WorkspaceDoorRefDto>();
        foreach (var door in scp.Doors)
        {
            doorRefs[door.LockOutputId] = new(door.Id, door.Number, door.Name, "Lock", colourOf[door.Id]);
            doorRefs[door.EntryReaderId] = new(door.Id, door.Number, door.Name, door.ExitReaderId is null ? "Reader" : "Entry reader", colourOf[door.Id], door.EntryCode);
            if (door.ExitReaderId is { } exit) { doorRefs[exit] = new(door.Id, door.Number, door.Name, "Exit reader", colourOf[door.Id], door.ExitCode); }
            if (door.DoorContactInputId is { } contact) { doorRefs[contact] = new(door.Id, door.Number, door.Name, "Door contact", colourOf[door.Id]); }
            if (door.ExitButtonInputId is { } button) { doorRefs[button] = new(door.Id, door.Number, door.Name, "Exit button", colourOf[door.Id]); }
        }

        var contacts = scp.Doors.Select(door => door.DoorContactInputId).OfType<Guid>().ToHashSet();
        var buttons = scp.Doors.Select(door => door.ExitButtonInputId).OfType<Guid>().ToHashSet();
        var locks = scp.Doors.Select(door => door.LockOutputId).ToHashSet();

        var readersBySio = scp.Readers
            .Select(reader => new WorkspaceReaderDto(
                reader,
                ReaderTerminal(reader.Number),
                doorRefs.GetValueOrDefault(reader.Id),
                StateOf(HardwareElementKind.Reader, reader.SioNumber, reader.Number, row => HardwareStatusText.ReaderTamper(row.Status, row.ReportedAtUtc, reader.Interface))))
            .ToLookup(reader => reader.Reader.SioPanelId);

        var sios = scp.SioPanels.Select(panel =>
        {
            var spec = HardwareCatalog.For(panel.Model);
            var inputs = panel.Inputs.Select(point => new WorkspacePointDto(
                    point.Id, panel.Number, point.Number, Label(spec.InputLabels, point.Number), point.Name,
                    PointRoles.ForInput(point.Dedicated, point.Monitored, contacts.Contains(point.Id), buttons.Contains(point.Id)),
                    doorRefs.GetValueOrDefault(point.Id), point.Contact, point.Supervised, point.Monitored, point.Dedicated, PulseSeconds: null,
                    StateOf(HardwareElementKind.Input, panel.Number, point.Number, row => HardwareStatusText.ChangeOfState(row.Status, row.ReportedAtUtc))))
                .ToList();
            var outputs = panel.Outputs.Select(point => new WorkspacePointDto(
                    point.Id, panel.Number, point.Number, Label(spec.OutputLabels, point.Number), point.Name,
                    PointRoles.ForOutput(locks.Contains(point.Id)), doorRefs.GetValueOrDefault(point.Id),
                    Contact: null, Supervised: false, Monitored: false, DedicatedInput.None, point.PulseSeconds,
                    StateOf(HardwareElementKind.Output, panel.Number, point.Number, row => HardwareStatusText.ChangeOfState(row.Status, row.ReportedAtUtc, isRelay: true))))
                .ToList();

            state.TryGetValue((HardwareElementKind.Sio, panel.Number, 0), out var sioRow);
            var sioOnline = sioRow is not null && sioRow.Status == 5;

            return new WorkspaceSioDto(
                panel,
                spec.Title,
                spec.Summary,
                spec.Source,
                spec.ReaderSlots,
                spec.GeneralInputs,
                inputs,
                outputs,
                readersBySio[panel.Id].OrderBy(reader => reader.Reader.Number).ToList(),
                sioRow is null ? null : HardwareStatusText.SioCommunication(sioRow.Status, sioRow.ReportedAtUtc),
                // ct_stat / pw_stat are valid only while the board is online (SDK 404).
                sioOnline ? HardwareStatusText.ChangeOfState(sioRow!.Detail1, sioRow.ReportedAtUtc) : null,
                sioOnline ? HardwareStatusText.ChangeOfState(sioRow!.Detail2, sioRow.ReportedAtUtc) : null,
                scp.SioPanels.Count(other => other.Port == SioPort.Rs485Port1),
                scp.SioPanels.Count(other => other.Port == SioPort.Rs485Port2));
        }).ToList();

        var readers = sios.SelectMany(sio => sio.Readers).ToList();
        var pointsById = sios.SelectMany(sio => sio.Inputs.Concat(sio.Outputs)).ToDictionary(point => point.Id);
        var readersById = readers.ToDictionary(reader => reader.Reader.Id);

        string At(WorkspacePointDto point) => $"{point.Terminal} · SIO {point.SioNumber}";
        string ReaderAt(WorkspaceReaderDto reader) => $"{reader.Terminal} · SIO {reader.Reader.SioNumber}";

        var doors = scp.Doors.OrderBy(door => door.Number).Select((door, position) =>
        {
            var entry = readersById[door.EntryReaderId];
            var exit = door.ExitReaderId is { } exitId ? readersById[exitId] : null;
            var lockPoint = pointsById[door.LockOutputId];
            var contact = door.DoorContactInputId is { } contactId ? pointsById[contactId] : null;
            var button = door.ExitButtonInputId is { } buttonId ? pointsById[buttonId] : null;
            var sioNumbers = new[] { entry.Reader.SioNumber, exit?.Reader.SioNumber, lockPoint.SioNumber, contact?.SioNumber, button?.SioNumber }
                .OfType<short>().Distinct().Order().ToList();

            return new WorkspaceDoorDto(
                door,
                ReaderAt(entry),
                exit is null ? null : ReaderAt(exit),
                At(lockPoint),
                contact is null ? null : At(contact),
                button is null ? null : At(button),
                entry.Reader.HasKeypad,
                sioNumbers,
                position % DoorColours,   // by position: paired exit ACRs make door numbers skip
                DoorChecks(door, entry.Reader.HasKeypad, exit?.Reader.HasKeypad),
                StateOf(HardwareElementKind.Door, -1, door.Number,
                    row => HardwareStatusText.Door(row.Detail2, row.Detail1, row.Status, contact is not null, row.ReportedAtUtc)));
        }).ToList();

        var checks = new List<WorkspaceCheckDto>();
        foreach (var door in doors)
        {
            checks.AddRange(door.Checks.Select(check => check with { Text = $"Access point {door.Door.Number} · {door.Door.Name}: {check.Text}" }));
        }

        foreach (var reader in readers.Where(reader => reader.Door is null))
        {
            checks.Add(new(CheckSeverity.Note, "readers", $"{reader.Reader.Name} ({ReaderAt(reader)}) is not on an access point yet, so it opens nothing."));
        }

        // Terminal sharing (slots 2-3 = second OSDP device). New edits are refused by the domain; this flags older data.
        foreach (var sio in sios)
        {
            var readerPorts = HardwareCatalog.For(sio.Panel.Model).ReaderPorts;
            var uses = sio.Readers
                .Select(reader => new ReaderTerminalUse(reader.Reader.Number, reader.Reader.Name, reader.Reader.Interface, reader.Reader.OsdpAddress, reader.Reader.OsdpBaudRate))
                .ToList();
            foreach (var use in uses)
            {
                if (ReaderTerminals.Check(use, uses.Where(other => other.Number < use.Number), readerPorts) is { } problem)
                {
                    checks.Add(new(CheckSeverity.Warning, "readers", $"{use.Name} ({ReaderTerminal(use.Number)} · SIO {sio.Panel.Number}): {problem}"));
                }
            }
        }

        // Input order (SDK §6.3.1): the compiler reverses a board's input order when its doors have the exit button on
        // a higher input than the contact. Doors wired both ways on one board cannot all be served.
        foreach (var sio in sios)
        {
            var wiredHere = scp.Doors
                .Where(door => door.DoorContactInputId is { } contactId && door.ExitButtonInputId is { } buttonId
                    && pointsById[contactId].SioNumber == sio.Panel.Number && pointsById[buttonId].SioNumber == sio.Panel.Number)
                .ToList();
            var order = InputScanOrders.Decide(wiredHere.Select(door =>
                (pointsById[door.DoorContactInputId!.Value].Number, pointsById[door.ExitButtonInputId!.Value].Number)));
            if (order == InputScanOrder.Conflict)
            {
                var lowerButton = wiredHere
                    .Where(door => pointsById[door.ExitButtonInputId!.Value].Number < pointsById[door.DoorContactInputId!.Value].Number)
                    .Select(door => door.Name);
                checks.Add(new(CheckSeverity.Warning, "doors",
                    $"SIO {sio.Panel.Number} · {sio.Panel.Name}: some access points have the exit button on a higher input than the "
                    + $"door contact and others on a lower one ({string.Join(", ", lowerButton)}). The board processes inputs in one "
                    + "order, so an exit at the first group can be reported as forced open. Wire every exit button on the same side "
                    + "of its contact (SDK §6.3.1)."));
            }
        }

        foreach (var sio in sios)
        {
            // HID: SIOs report no tamper / power transactions of their own — only a monitor point on these inputs does
            // (SDK §6.3.1), so an unmonitored one is silent.
            var silent = sio.Inputs
                .Where(point => point.Dedicated != DedicatedInput.None && !point.Monitored)
                .Select(point => point.Dedicated switch
                {
                    DedicatedInput.Tamper => "the enclosure tamper (opening the cabinet)",
                    DedicatedInput.AcFail => "AC fail (mains power lost)",
                    _ => "battery fail (backup battery low or missing)",
                })
                .ToList();
            if (silent.Count > 0)
            {
                checks.Add(new(CheckSeverity.Note, "power",
                    $"SIO {sio.Panel.Number} · {sio.Panel.Name}: not monitored, so no event is raised for {string.Join(", ", silent)}. "
                    + "Monitor them under Enclosure & power once they are wired."));
            }
        }

        // The compiler sends 113 only for monitored inputs outside the access points (door contacts and exit buttons
        // report through their ACR), so with none the controller reports no input change at all.
        if (!sios.Any(sio => sio.Inputs.Any(point => point.Monitored && point.Door is null)))
        {
            checks.Add(new(CheckSeverity.Note, "inputs",
                "no input outside the access points is monitored, so this version sends no monitor point (command 113) and "
                + "the controller reports no input change (7:x), tamper, AC fail and battery fail included. Door contacts and "
                + "exit buttons still report through their access point. Tick Monitored on the inputs that are wired."));
        }

        var reportedAt = states.Count == 0 ? (DateTimeOffset?)null : states.Max(row => row.ReportedAtUtc);
        return new ScpWorkspaceDto(scp, sios, readers, doors, checks, changes, reportedAt);
    }

    /// <summary>
    /// Reader numbers 0 / 1 are the board's READER 1 / READER 2 terminals; 2 / 3 are the second OSDP device on the same
    /// terminals (HID sample 04_four_osdp_readers; spec open item 14, to confirm on the bench).
    /// </summary>
    public static string ReaderTerminal(short readerNumber) => readerNumber switch
    {
        0 => "READER 1",
        1 => "READER 2",
        2 => "READER 1 (2nd OSDP)",
        3 => "READER 2 (2nd OSDP)",
        _ => $"Reader {readerNumber}",
    };

    private static string Label(IReadOnlyList<string> labels, short number) =>
        number >= 0 && number < labels.Count ? labels[number] : $"#{number}";

    private static List<WorkspaceCheckDto> DoorChecks(DoorDto door, bool entryReaderHasKeypad, bool? exitReaderHasKeypad)
    {
        var checks = new List<WorkspaceCheckDto>();
        if (door.DoorContactInputId is null)
        {
            // Forced-open and held-open are reported from the door contact (115 door_sio / door_number; 9:x).
            checks.Add(new(CheckSeverity.Warning, "doors", "no contact, so the controller cannot report forced-open or held-open."));
        }

        if (door.ExitButtonInputId is null && door.ExitReaderId is null)
        {
            checks.Add(new(CheckSeverity.Warning, "doors", "no exit button and no exit reader — check that people can still get out."));
        }

        if (door.AccessMode is DoorAccessMode.CardAndPin or DoorAccessMode.CardOrPin && !entryReaderHasKeypad)
        {
            checks.Add(new(CheckSeverity.Warning, "doors", "the access mode needs a PIN, but the entry reader is set up without a keypad."));
        }

        // The exit reader is its own ACR with its own mode (SDK §8.2); without a keypad a PIN mode locks people in.
        if (exitReaderHasKeypad == false && door.ExitAccessMode is DoorAccessMode.CardAndPin or DoorAccessMode.CardOrPin)
        {
            checks.Add(new(CheckSeverity.Warning, "doors", "the exit reader's mode needs a PIN, but the exit reader is set up without a keypad."));
        }

        return checks;
    }
}
