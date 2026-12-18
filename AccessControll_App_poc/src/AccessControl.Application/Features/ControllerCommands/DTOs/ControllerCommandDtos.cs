using AccessControl.Domain.Enums.ControllerCommands;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.ControllerCommands.DTOs;

/// <summary>One outbox command as the Web shows it.</summary>
public sealed record ControllerCommandDto(
    Guid Id,
    ControllerCommandKind Kind,
    short AcrNumber,
    string TargetName,
    ControllerCommandStatus Status,
    DateTimeOffset RequestedAtUtc,
    string? RequestedBy,
    DateTimeOffset? CompletedAtUtc,
    string? FailureReason);

/// <summary>A pending command whose controller is accepted and online: what the Gateway posts, to which driver ID.</summary>
public sealed record DispatchableCommandDto(
    Guid Id,
    int DriverScpId,
    ControllerCommandKind Kind,
    short AcrNumber,
    string TargetName);

/// <summary>What linking a reader needs to know about it (draft configuration).</summary>
/// <param name="AcrNumber">The ACR that reads it: its access point's number, or the paired exit ACR; null when on no access point.</param>
public sealed record ReaderLinkTargetDto(
    string ReaderName,
    ReaderInterface Interface,
    bool SecureChannel,
    short? AcrNumber,
    int? PublishedVersion);
