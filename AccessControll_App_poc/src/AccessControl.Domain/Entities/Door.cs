using AccessControl.Domain.Common.Entities;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Domain.Entities;

/// <summary>
/// A door controlled by the controller (an access control reader, ACR — command 115): its reader(s), lock relay,
/// door contact and exit button, lock times and access mode. Part of the <see cref="Scp"/> aggregate; the rules that
/// involve other readers and points (same controller, one door per point) are enforced by <see cref="Scp"/>.
/// </summary>
public sealed class Door : BaseEntity
{
    public const int NameMaxLength = 100;
    public const short DefaultStrikeMinSeconds = 1;
    public const short DefaultStrikeMaxSeconds = 5;
    public const short MaxStrikeSeconds = 255;
    public const short DefaultHeldOpenSeconds = 300;   // 5 minutes — MoM asks 5-10 min; unit / range: open item 7
    public const short MaxHeldOpenSeconds = 3600;

    private Door()
    {
    }

    /// <summary>ACR number of the entry side on the controller (0-63) — the primary ACR of a paired door.</summary>
    public short Number { get; private set; }

    public string Name { get; private set; } = null!;
    public Guid EntryReaderId { get; private set; }

    /// <summary>
    /// Optional reader on the other side. It becomes a second, paired ACR (command 115 secondary reader, SDK §8.1.3)
    /// so entry and exit events carry different ACR numbers (docs/plans/step-4-publish-and-provisioning.md §4.1).
    /// </summary>
    public Guid? ExitReaderId { get; private set; }

    /// <summary>
    /// ACR number of the exit reader's paired ACR; set whenever <see cref="ExitReaderId"/> is set. Assigned by the
    /// controller and kept stable while the exit reader stays, because events and access levels refer to it.
    /// </summary>
    public short? ExitAcrNumber { get; private set; }

    public Guid LockOutputId { get; private set; }
    public Guid? DoorContactInputId { get; private set; }
    public Guid? ExitButtonInputId { get; private set; }
    public short StrikeMinSeconds { get; private set; }
    public short StrikeMaxSeconds { get; private set; }
    public short HeldOpenSeconds { get; private set; }
    public DoorAccessMode AccessMode { get; private set; }

    /// <summary>
    /// Access mode of the exit reader's paired ACR; set exactly when <see cref="ExitReaderId"/> is. The two ACRs of a
    /// paired door need not run in the same mode (SDK §8.2), so a keypad-less exit reader can stay Card only on a
    /// PIN door.
    /// </summary>
    public DoorAccessMode? ExitAccessMode { get; private set; }

    /// <summary>Exit reader mode used when none is given: card only works at every reader.</summary>
    public const DoorAccessMode DefaultExitAccessMode = DoorAccessMode.CardOnly;

    /// <summary>Door, gate, turnstile or barrier — display only (UI label "access point"); see <see cref="AccessPointType"/>.</summary>
    public AccessPointType Type { get; private set; } = AccessPointType.Door;

    /// <summary>The location people enter here: a site, building, area or room in the controller's site.</summary>
    public Guid LeadsToId { get; private set; }

    /// <summary>
    /// Tells several access points into the same location apart in their generated names (1 is not shown). Kept while
    /// <see cref="LeadsToId"/> stays; emptied when the controller is deleted, so the number is free again.
    /// </summary>
    public short? LeadsToOrder { get; private set; }

    /// <summary>The location people come from; empty = outside.</summary>
    public Guid? FromId { get; private set; }

    public AccessPointPurpose Purpose { get; private set; }

    /// <summary>Set exactly when <see cref="ExitReaderId"/> is.</summary>
    public ExitReaderMeaning? ExitMeaning { get; private set; }

    public bool CountsForAttendance { get; private set; }

    internal static string NormalizeName(string? name) => (name ?? string.Empty).Trim();

    internal static Door CreateEmpty() => new();

    /// <summary>Validates the door's own values; references are validated by the controller before calling.</summary>
    internal Result Apply(
        short number,
        string name,
        Guid entryReaderId,
        Guid? exitReaderId,
        short? exitAcrNumber,
        Guid lockOutputId,
        Guid? doorContactInputId,
        Guid? exitButtonInputId,
        short strikeMinSeconds,
        short strikeMaxSeconds,
        short heldOpenSeconds,
        DoorAccessMode accessMode,
        DoorAccessMode? exitAccessMode,
        AccessPointType type,
        DoorPlacement placement)
    {
        var trimmedName = NormalizeName(name);
        if (trimmedName.Length is 0 or > NameMaxLength)
        {
            return Invalid($"Access point name is required and must be at most {NameMaxLength} characters.");
        }

        if (strikeMinSeconds is < 1 or > MaxStrikeSeconds || strikeMaxSeconds is < 1 or > MaxStrikeSeconds)
        {
            return Invalid($"Lock times must be between 1 and {MaxStrikeSeconds} seconds.");
        }

        if (strikeMaxSeconds < strikeMinSeconds)
        {
            return Invalid("Maximum lock time cannot be shorter than the minimum lock time.");
        }

        if (heldOpenSeconds is < 1 or > MaxHeldOpenSeconds)
        {
            return Invalid($"Held-open alarm time must be between 1 and {MaxHeldOpenSeconds} seconds.");
        }

        if (!Enum.IsDefined(accessMode))
        {
            return Invalid("Access mode is not valid.");
        }

        var effectiveExitMode = exitReaderId is null ? (DoorAccessMode?)null : exitAccessMode ?? DefaultExitAccessMode;
        if (effectiveExitMode is { } exitMode && !Enum.IsDefined(exitMode))
        {
            return Invalid("Exit reader access mode is not valid.");
        }

        if (!Enum.IsDefined(type))
        {
            return Invalid("Access point type is not valid.");
        }

        if (type == AccessPointType.Barrier)
        {
            return Invalid("Vehicle barriers are not supported in this phase (spec §3.8 rule 8). Choose Door, Gate or Turnstile.");
        }

        if (placement.LeadsToId == Guid.Empty || placement.LeadsToOrder < 1)
        {
            return Invalid("Choose the location this access point leads to.");
        }

        if (placement.FromId == placement.LeadsToId)
        {
            return Invalid("An access point connects two different locations.");
        }

        if (!Enum.IsDefined(placement.Purpose))
        {
            return Invalid("Access point purpose is not valid.");
        }

        var exitMeaning = exitReaderId is null ? (ExitReaderMeaning?)null : placement.ExitMeaning ?? ExitReaderMeaning.Leaving;
        if (exitMeaning is { } meaning && !Enum.IsDefined(meaning))
        {
            return Invalid("Exit reader meaning is not valid.");
        }

        if (exitMeaning == ExitReaderMeaning.EnteringFrom && placement.FromId is null)
        {
            return Invalid("The exit reader can only enter another location when the access point does not come from outside.");
        }

        Number = number;
        Name = trimmedName;
        EntryReaderId = entryReaderId;
        ExitReaderId = exitReaderId;
        ExitAcrNumber = exitReaderId is null ? null : exitAcrNumber;
        LockOutputId = lockOutputId;
        DoorContactInputId = doorContactInputId;
        ExitButtonInputId = exitButtonInputId;
        StrikeMinSeconds = strikeMinSeconds;
        StrikeMaxSeconds = strikeMaxSeconds;
        HeldOpenSeconds = heldOpenSeconds;
        AccessMode = accessMode;
        ExitAccessMode = effectiveExitMode;
        Type = type;
        LeadsToId = placement.LeadsToId;
        LeadsToOrder = placement.LeadsToOrder;
        FromId = placement.FromId;
        Purpose = placement.Purpose;
        ExitMeaning = exitMeaning;
        CountsForAttendance = placement.CountsForAttendance;
        return Result.Success();
    }

    /// <summary>The ACR numbers this door occupies on the controller: its own number and, if paired, the exit ACR.</summary>
    internal IEnumerable<short> UsedAcrNumbers() => ExitAcrNumber is { } exitAcr ? [Number, exitAcr] : [Number];

    /// <summary>Every reader and point this door uses (for "one door per reader / point" checks).</summary>
    internal IEnumerable<Guid> UsedReaderIds() => ExitReaderId is { } exit ? [EntryReaderId, exit] : [EntryReaderId];

    internal IEnumerable<Guid> UsedInputIds()
    {
        if (DoorContactInputId is { } contact)
        {
            yield return contact;
        }

        if (ExitButtonInputId is { } exitButton)
        {
            yield return exitButton;
        }
    }

    private static Result Invalid(string message) => Result.Failure(Scp.ValidationErrorCode, message);
}
