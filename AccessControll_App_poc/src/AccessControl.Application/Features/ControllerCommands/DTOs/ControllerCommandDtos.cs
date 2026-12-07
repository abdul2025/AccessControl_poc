using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.ControllerCommands;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.ControllerCommands.DTOs;

/// <summary>One outbox command as the Web shows it.</summary>
/// <param name="Card">The card of a simulated read; null for other kinds.</param>
public sealed record ControllerCommandDto(
    Guid Id,
    ControllerCommandKind Kind,
    short AcrNumber,
    string TargetName,
    ControllerCommandStatus Status,
    DateTimeOffset RequestedAtUtc,
    string? RequestedBy,
    DateTimeOffset? CompletedAtUtc,
    string? FailureReason,
    SimulatedCard? Card = null);

/// <summary>A pending command whose controller is accepted and online: what the Gateway posts, to which driver ID.</summary>
/// <param name="Card">The card of a simulated read (342 / 331); null for other kinds.</param>
public sealed record DispatchableCommandDto(
    Guid Id,
    int DriverScpId,
    ControllerCommandKind Kind,
    short AcrNumber,
    string TargetName,
    SimulatedCard? Card = null);

/// <summary>What linking a reader needs to know about it (draft configuration).</summary>
/// <param name="AcrNumber">The ACR that reads it: its access point's number, or the paired exit ACR; null when on no access point.</param>
public sealed record ReaderLinkTargetDto(
    string ReaderName,
    ReaderInterface Interface,
    bool SecureChannel,
    short? AcrNumber,
    int? PublishedVersion);

/// <summary>How the user describes the simulated card.</summary>
public enum SimulatedReadInput
{
    /// <summary>A card layout (defined format or HID preset) + facility code + card number → the app builds the bits (342).</summary>
    Layout = 1,

    /// <summary>Bit count + bits in hex, sent as they are (342).</summary>
    CustomBits = 2,

    /// <summary>Format number + facility code + card number, no bit decoding (331).</summary>
    DecodedCard = 3,
}

/// <summary>A request to simulate a card read at one ACR of a controller.</summary>
/// <param name="LayoutKey">For <see cref="SimulatedReadInput.Layout"/>: a key from <see cref="SimulationLayoutDto.Key"/>.</param>
public sealed record SimulateCardReadDto(
    short AcrNumber,
    SimulatedReadInput Input,
    string? LayoutKey,
    long? FacilityCode,
    long? CardNumber,
    short? BitCount,
    string? RawHex,
    short? FormatNumber);

/// <summary>An ACR of the controller's applied configuration: a door's entry ACR or its paired exit ACR.</summary>
public sealed record SimulationAccessPointDto(short AcrNumber, string Name);

/// <summary>A layout the simulated bits can be built with: a card format the controller has, or one of HID's presets.</summary>
/// <param name="Key">"F:&lt;number&gt;" for a format on the controller, "P:&lt;preset key&gt;" for a HID preset.</param>
/// <param name="FormatNumber">Set for a format on the controller (also usable for a decoded read, 331).</param>
/// <param name="DefaultFacilityCode">The facility code the format checks, when it checks one.</param>
public sealed record SimulationLayoutDto(string Key, string Name, bool HasFacilityCode, short? FormatNumber, long? DefaultFacilityCode);

/// <summary>What the simulate form offers for one controller, from its applied configuration.</summary>
public sealed record SimulationOptionsDto(
    Guid ScpId,
    string ScpName,
    short ScpNumber,
    bool IsOnline,
    int? AppliedVersion,
    IReadOnlyList<SimulationAccessPointDto> AccessPoints,
    IReadOnlyList<SimulationLayoutDto> Layouts);

/// <summary>Repository answer: the controller, whether it is online, and the snapshot of the version applied on it.</summary>
public sealed record SimulationTargetDto(string ScpName, short ScpNumber, bool IsOnline, int? AppliedVersion, string? AppliedSnapshotJson);
