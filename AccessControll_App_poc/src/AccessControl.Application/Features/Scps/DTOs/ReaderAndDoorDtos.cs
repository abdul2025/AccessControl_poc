using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.Scps.DTOs;

public sealed record ReaderDto(
    Guid Id,
    Guid SioPanelId,
    short SioNumber,
    short Number,
    string Name,
    ReaderModel Model,
    ReaderInterface Interface,
    short OsdpAddress,
    OsdpBaudRate OsdpBaudRate,
    bool SecureChannel,
    bool HasKeypad,
    string? Description);

/// <summary>A door with the names of the reader(s), points and locations it uses, for display.</summary>
/// <param name="From">Path and name; <c>null</c> = outside.</param>
/// <param name="Code">Generated name without direction (<see cref="AccessPointCodes"/>).</param>
public sealed record DoorDto(
    Guid Id,
    short Number,
    string Name,
    Guid EntryReaderId,
    string EntryReaderName,
    Guid? ExitReaderId,
    string? ExitReaderName,
    short? ExitAcrNumber,
    Guid LockOutputId,
    string LockOutputName,
    Guid? DoorContactInputId,
    string? DoorContactInputName,
    Guid? ExitButtonInputId,
    string? ExitButtonInputName,
    short StrikeMinSeconds,
    short StrikeMaxSeconds,
    short HeldOpenSeconds,
    DoorAccessMode AccessMode,
    DoorAccessMode? ExitAccessMode,
    AccessPointType Type,
    Guid LeadsToId,
    string LeadsTo,
    Guid? FromId,
    string? From,
    string Code,
    AccessPointPurpose Purpose,
    ExitReaderMeaning? ExitMeaning,
    bool CountsForAttendance)
{
    public string EntryCode => AccessPointCodes.Entry(Code);

    public string? ExitCode => ExitReaderId is null ? null : AccessPointCodes.Exit(Code);
}

/// <summary>Add or change a reader; carries the controller's row version (code-style pattern 1).</summary>
public sealed record ReaderWriteDto(
    Guid SioPanelId,
    short Number,
    string Name,
    ReaderModel Model,
    ReaderInterface Interface,
    short OsdpAddress,
    OsdpBaudRate OsdpBaudRate,
    bool SecureChannel,
    bool HasKeypad,
    string? Description,
    byte[] RowVersion);

/// <summary>How a door's contact or exit button is wired: normally closed / open, end-of-line resistors (command 110).</summary>
public sealed record InputWiringDto(InputContact Contact, bool Supervised);

/// <summary>
/// Add or change a door; carries the controller's row version (code-style pattern 1). The wiring values, when given, are
/// stored on the chosen contact / exit button input in the same save.
/// </summary>
public sealed record DoorWriteDto(
    short Number,
    string Name,
    Guid EntryReaderId,
    Guid? ExitReaderId,
    Guid LockOutputId,
    Guid? DoorContactInputId,
    Guid? ExitButtonInputId,
    short StrikeMinSeconds,
    short StrikeMaxSeconds,
    short HeldOpenSeconds,
    DoorAccessMode AccessMode,
    DoorAccessMode? ExitAccessMode,
    AccessPointType Type,
    Guid LeadsToId,
    Guid? FromId,
    AccessPointPurpose Purpose,
    ExitReaderMeaning? ExitMeaning,
    bool CountsForAttendance,
    byte[] RowVersion,
    InputWiringDto? DoorContactWiring = null,
    InputWiringDto? ExitButtonWiring = null);
