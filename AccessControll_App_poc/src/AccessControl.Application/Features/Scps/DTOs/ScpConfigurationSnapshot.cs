using System.Text.Json.Serialization;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.Scps.DTOs;

/// <summary>
/// The controller's configuration as published (spec §3.7 rule 1) — hardware plus the system-wide card formats: everything the Gateway needs to build the
/// SDK command list, with references expressed as hardware positions (SIO + number) instead of database ids, so the
/// snapshot stands on its own. Stored as JSON on the version row; never changed after publishing.
/// </summary>
public sealed record ScpConfigurationSnapshot(
    int Version,
    short ScpNumber,
    ScpModel Model,
    ConnectionMode ConnectionMode,
    SnapshotAllocation Allocation,
    IReadOnlyList<SnapshotSio> Sios,
    IReadOnlyList<SnapshotReader> Readers,
    IReadOnlyList<SnapshotDoor> Doors,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<SnapshotCardFormat>? CardFormats = null)
{
    /// <summary>
    /// The card formats (1102) this version defines. Null when there are none, so versions published before formats
    /// existed keep the same JSON and hash.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<SnapshotCardFormat> EffectiveCardFormats => CardFormats ?? [];
}

/// <param name="PinDigits">Null = the default length, so versions published before this setting keep the same JSON and hash.</param>
public sealed record SnapshotAllocation(
    int Transactions,
    int Cards,
    short AccessLevelsPerCard,
    int GmtOffsetSeconds,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] short? PinDigits = null)
{
    [JsonIgnore]
    public short EffectivePinDigits => PinDigits ?? ScpAllocation.DefaultPinDigits;
}

public sealed record SnapshotSio(
    short Number,
    SioModel Model,
    SioPort Port,
    short Address,
    string Name,
    IReadOnlyList<SnapshotInput> Inputs,
    IReadOnlyList<SnapshotOutput> Outputs);

public sealed record SnapshotInput(short Number, string Name, InputContact Contact, bool Supervised, bool Monitored, DedicatedInput Dedicated);

public sealed record SnapshotOutput(short Number, string Name, short PulseSeconds);

/// <summary>A point or reader on a given SIO.</summary>
public sealed record SnapshotPointRef(short Sio, short Number);

public sealed record SnapshotReader(
    short Sio,
    short Number,
    string Name,
    string Model,
    ReaderInterface Interface,
    short OsdpAddress,
    OsdpBaudRate OsdpBaudRate,
    bool SecureChannel,
    bool HasKeypad);

/// <summary>A door; <see cref="ExitAcrNumber"/> is set exactly when <see cref="ExitReader"/> is (paired ACRs).</summary>
public sealed record SnapshotDoor(
    short Number,
    string Name,
    SnapshotPointRef EntryReader,
    SnapshotPointRef? ExitReader,
    short? ExitAcrNumber,
    SnapshotPointRef Lock,
    SnapshotPointRef? DoorContact,
    SnapshotPointRef? ExitButton,
    short StrikeMinSeconds,
    short StrikeMaxSeconds,
    short HeldOpenSeconds,
    DoorAccessMode AccessMode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DoorAccessMode? ExitAccessMode = null)
{
    /// <summary>
    /// Mode of the paired exit ACR. Versions published before the exit mode existed carry none and keep the door's mode,
    /// so they compile to the same commands and hash as before.
    /// </summary>
    [JsonIgnore]
    public DoorAccessMode EffectiveExitAccessMode => ExitAccessMode ?? AccessMode;
}

/// <summary>
/// A card format (command 1102, Wiegand) as published; system-wide, so every controller holds the same list.
/// <see cref="FacilityCode"/> is the value sent: −1 = not checked.
/// </summary>
public sealed record SnapshotCardFormat(
    short Number,
    string Name,
    int FacilityCode,
    int Offset,
    short Flags,
    short Bits,
    short EvenParityLength,
    short EvenParityStart,
    short OddParityLength,
    short OddParityStart,
    short FacilityLength,
    short FacilityStart,
    short CardNumberLength,
    short CardNumberStart,
    short IssueCodeLength,
    short IssueCodeStart);
