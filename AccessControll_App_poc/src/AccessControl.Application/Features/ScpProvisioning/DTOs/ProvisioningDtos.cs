using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.ScpProvisioning.DTOs;

/// <summary>What the Gateway does with a controller that called in (spec §5.0, §3.7 rule 4).</summary>
public enum IdentifyOutcome
{
    /// <summary>No record has this serial: listed as an available controller, not accepted.</summary>
    Unknown = 1,

    /// <summary>A user rejected it: ignored, not accepted.</summary>
    Rejected = 2,

    /// <summary>A record has this serial: accept with that record's allocation.</summary>
    Matched = 3,

    /// <summary>The record has this serial but is an IP Server controller: not accepted, reported.</summary>
    WrongConnectionMode = 4,

    /// <summary>
    /// IP Server: the controller at the record's address reports another serial than the record's (or than the one it
    /// reported first): not accepted, reported (step 4e).
    /// </summary>
    SerialMismatch = 5,
}

/// <summary>The controller record a serial belongs to, with what acceptance (1107 / 1105) needs.</summary>
public sealed record ScpMatchDto(Guid ScpId, short ScpNumber, string Name, ConnectionMode ConnectionMode, SnapshotAllocation Allocation);

/// <param name="ExpectedSerialNumber">For <see cref="IdentifyOutcome.SerialMismatch"/>: the serial the record expects.</param>
public sealed record IdentifyResultDto(IdentifyOutcome Outcome, ScpMatchDto? Match, int? ExpectedSerialNumber = null);

/// <summary>
/// An IP Server controller record the Gateway connects to (spec §5.4; step 4e): 12 / 1013 / 207 with this address,
/// pre-connect 1107 / 1105 with this allocation.
/// </summary>
/// <param name="ScpId">The controller record, or the available controller's row when only its identity is read.</param>
/// <param name="Allocation">
/// <c>null</c> for an available controller: the Gateway only reads its ID report, so no 1107 / 1105 / 1116 is posted.
/// </param>
public sealed record IpServerTargetDto(Guid ScpId, short ScpNumber, string Name, string Host, int Port, SnapshotAllocation? Allocation);

/// <summary>An available IP Server controller whose ID report the Gateway still has to read.</summary>
public sealed record PendingIpServerDto(Guid PendingScpId, string Host, int Port);

/// <param name="IsListed">False when the row was removed meanwhile.</param>
/// <param name="Linked">The controller record that already carries this serial, if any.</param>
public sealed record PendingAnsweredDto(bool IsListed, ScpMatchDto? Linked);

/// <summary>An IP Server record and the serials it is identified by: the record's own, else the first one reported.</summary>
public sealed record IpServerIdentityDto(ScpMatchDto Match, int? SerialNumber, int? ReportedSerialNumber);

/// <summary>
/// A published version the Gateway has not compiled yet, with every earlier version of the same controller (oldest
/// first): what those defined and this one no longer has is cleared on the controller (spec §3.7 rule 3a).
/// </summary>
public sealed record UncompiledVersionDto(Guid VersionId, short ScpNumber, int Version, string SnapshotJson, IReadOnlyList<string> EarlierSnapshotsJson);

/// <summary>One compiled SDK command, in send order; the order is assigned when the list is stored.</summary>
public sealed record CompiledCommandDto(ScpCommandPhase Phase, short CommandNumber, string Target, string Text);

/// <summary>A controller's latest published version and what the Gateway last applied (apply engine, milestone 4c).</summary>
public sealed record ApplyTargetDto(Guid VersionId, int Version, bool IsCompiled, string? CompileError, int? AppliedVersion);

/// <summary>What the apply engine recompiles and checks against the stored <see cref="CommandHash"/> before sending.</summary>
public sealed record ApplyInputDto(
    Guid VersionId,
    short ScpNumber,
    int Version,
    string CommandHash,
    string SnapshotJson,
    IReadOnlyList<string> EarlierSnapshotsJson);

/// <summary>One command of an apply run and the controller's answer.</summary>
public sealed record ApplyStepDto(
    int Order,
    short CommandNumber,
    string Target,
    ScpCommandResult Result,
    int? Tag,
    string? Detail,
    DateTimeOffset AtUtc);
