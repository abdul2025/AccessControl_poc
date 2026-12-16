using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.Scps;

/// <summary>
/// What "Standard door" fills in: the next free reader with the lock relay, door contact and exit button HID's X1100
/// sample wires for it (aero_config_files 01_X1100_init.ini — READER N+1, Relay 2N+1, contact IN 2N+1, exit IN 2N+2, so
/// Relays 2 and 4 stay free for auxiliary use; board labels, N = zero-based terminal).
/// Only a proposal for the form: the user can still change every field.
/// </summary>
/// <param name="Notes">What could not follow the standard layout, and reminders for the wiring.</param>
public sealed record StandardDoorProposal(
    Guid? EntryReaderId,
    Guid? LockOutputId,
    Guid? DoorContactInputId,
    Guid? ExitButtonInputId,
    IReadOnlyList<string> Notes);

public static class StandardDoorLayout
{
    public static StandardDoorProposal Propose(ScpDto scp)
    {
        var notes = new List<string>();
        var usedReaders = scp.Doors.SelectMany(door => door.ExitReaderId is { } exit ? [door.EntryReaderId, exit] : new[] { door.EntryReaderId }).ToHashSet();
        var usedRelays = scp.Doors.Select(door => door.LockOutputId).ToHashSet();
        var usedInputs = scp.Doors.SelectMany(door => new[] { door.DoorContactInputId, door.ExitButtonInputId }).OfType<Guid>().ToHashSet();

        var reader = scp.Readers
            .Where(candidate => !usedReaders.Contains(candidate.Id))
            .OrderBy(candidate => candidate.SioNumber).ThenBy(candidate => candidate.Number)
            .FirstOrDefault();
        if (reader is null)
        {
            notes.Add("No free reader: add a reader first.");
            return new StandardDoorProposal(null, null, null, null, notes);
        }

        var panel = scp.SioPanels.First(sio => sio.Number == reader.SioNumber);
        var terminal = ReaderTerminals.TerminalOf(reader.Number, panel.ReaderPorts);

        // Relay: HID's layout uses Relay 2N+1 (point number 2N) for zero-based terminal N; otherwise the
        // first free relay of the same board.
        var freeRelays = panel.Outputs.Where(output => !usedRelays.Contains(output.Id)).OrderBy(output => output.Number).ToList();
        var relay = freeRelays.FirstOrDefault(output => output.Number == terminal * 2) ?? freeRelays.FirstOrDefault();
        if (relay is null)
        {
            notes.Add($"SIO {panel.Number} has no free relay for the lock: choose one on another board.");
        }

        // Inputs: HID's layout puts the contact on IN 2N+1 and the exit button on IN 2N+2 (point numbers 2N
        // and 2N+1); otherwise the first two free
        // general inputs of the same board.
        var freeInputs = panel.Inputs
            .Where(input => input.Dedicated == DedicatedInput.None && !usedInputs.Contains(input.Id))
            .OrderBy(input => input.Number)
            .ToList();
        var pair = PreferredPair(freeInputs, terminal * 2) ?? (freeInputs.Count >= 2 ? (freeInputs[0], freeInputs[1]) : null);
        InputPointDto? contact = null;
        InputPointDto? exitButton = null;
        if (pair is var (lower, higher))
        {
            // Follow the order the board's existing doors use, so one input-order setting (109 flags 0x20, SDK §6.3.1)
            // suits every door on it; with no such door, HID's order (contact below exit button).
            // NC / NO is chosen on the form itself (contact normally closed, exit button normally open by default).
            (contact, exitButton) = HasExitBelowContact(scp, panel) ? (higher, lower) : (lower, higher);
        }
        else
        {
            notes.Add($"SIO {panel.Number} has fewer than two free general inputs: choose the door contact and exit button yourself.");
        }

        return new StandardDoorProposal(reader.Id, relay?.Id, contact?.Id, exitButton?.Id, notes);
    }

    private static (InputPointDto, InputPointDto)? PreferredPair(List<InputPointDto> freeInputs, int firstNumber)
    {
        var first = freeInputs.FirstOrDefault(input => input.Number == firstNumber);
        var second = freeInputs.FirstOrDefault(input => input.Number == firstNumber + 1);
        return first is not null && second is not null ? (first, second) : null;
    }

    /// <summary>True when the board already has doors wired exit-button-below-contact (they need the normal order).</summary>
    private static bool HasExitBelowContact(ScpDto scp, SioPanelDto panel) => scp.Doors.Any(door =>
        door.DoorContactInputId is { } contactId && door.ExitButtonInputId is { } buttonId
        && panel.Inputs.FirstOrDefault(input => input.Id == contactId) is { } contactInput
        && panel.Inputs.FirstOrDefault(input => input.Id == buttonId) is { } buttonInput
        && buttonInput.Number < contactInput.Number);
}
