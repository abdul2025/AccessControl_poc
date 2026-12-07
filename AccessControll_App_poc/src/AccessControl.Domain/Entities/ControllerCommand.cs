using AccessControl.Domain.Common.Entities;
using AccessControl.Domain.Enums.ControllerCommands;

namespace AccessControl.Domain.Entities;

/// <summary>
/// One operational request for a controller in the command outbox (spec §3.3, §3.7 rule 9): written by the Web as
/// intent, sent by the Gateway, completed from the controller's command status. Not versioned and not part of the
/// published configuration. A request that cannot be sent within <see cref="PendingLifetime"/> fails instead of
/// running later — an operational action (e.g. linking a reader) only makes sense while someone is at the hardware.
/// </summary>
public sealed class ControllerCommand : BaseEntity
{
    public const int TargetNameMaxLength = 200;
    public const int FailureReasonMaxLength = 500;
    public const int RequestedByMaxLength = 450;
    public const string ValidationErrorCode = "ControllerCommand.Validation";

    public static readonly TimeSpan PendingLifetime = TimeSpan.FromMinutes(5);

    private ControllerCommand()
    {
    }

    public Guid ScpId { get; private set; }
    public ControllerCommandKind Kind { get; private set; }

    /// <summary>The ACR the command acts on (reader linking: the reader's entry or paired exit ACR).</summary>
    public short AcrNumber { get; private set; }

    /// <summary>What the user picked, for the history list (e.g. the reader's short name).</summary>
    public string TargetName { get; private set; } = null!;

    public ControllerCommandStatus Status { get; private set; }
    public DateTimeOffset RequestedAtUtc { get; private set; }
    public string? RequestedBy { get; private set; }
    public DateTimeOffset? SentAtUtc { get; private set; }

    /// <summary>The driver ID the command was posted to and its tag, to match the command status reply.</summary>
    public int? SessionScpNumber { get; private set; }
    public int? DriverTag { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public string? FailureReason { get; private set; }

    // The card of a simulated read (342 / 331); null for every other kind. Stored as plain columns, read as SimulatedCard.
    public short? CardBitCount { get; private set; }
    public string? CardRawHex { get; private set; }
    public short? CardFormatNumber { get; private set; }
    public long? CardFacilityCode { get; private set; }
    public long? CardNumber { get; private set; }
    public long? CardIssueCode { get; private set; }

    public SimulatedCard? SimulatedCard =>
        SimulatedCard.FromStored(CardBitCount, CardRawHex, CardFormatNumber, CardFacilityCode, CardNumber, CardIssueCode);

    public bool IsOpen => Status is ControllerCommandStatus.Pending or ControllerCommandStatus.Sent;

    public static ControllerCommand Request(
        Guid scpId,
        ControllerCommandKind kind,
        short acrNumber,
        string targetName,
        DateTimeOffset nowUtc,
        string? requestedBy) => new()
    {
        ScpId = scpId,
        Kind = kind,
        AcrNumber = acrNumber,
        TargetName = targetName.Length <= TargetNameMaxLength ? targetName : targetName[..TargetNameMaxLength],
        Status = ControllerCommandStatus.Pending,
        RequestedAtUtc = nowUtc,
        RequestedBy = requestedBy,
    };

    /// <summary>
    /// A host-simulated card read at <paramref name="acrNumber"/>: 342 for raw bits, 331 for a decoded card. The
    /// controller handles it like a real read — a valid card unlocks the door.
    /// </summary>
    public static ControllerCommand RequestSimulatedCardRead(
        Guid scpId,
        short acrNumber,
        string targetName,
        SimulatedCard card,
        DateTimeOffset nowUtc,
        string? requestedBy)
    {
        var command = Request(
            scpId,
            card.IsRaw ? ControllerCommandKind.SimulateCardReadRaw : ControllerCommandKind.SimulateCardRead,
            acrNumber,
            targetName,
            nowUtc,
            requestedBy);
        command.CardBitCount = card.BitCount;
        command.CardRawHex = card.RawHex;
        command.CardFormatNumber = card.FormatNumber;
        command.CardFacilityCode = card.FacilityCode;
        command.CardNumber = card.CardNumber;
        command.CardIssueCode = card.IssueCode;
        return command;
    }

    public void MarkSent(int sessionScpNumber, int driverTag, DateTimeOffset nowUtc)
    {
        Status = ControllerCommandStatus.Sent;
        SessionScpNumber = sessionScpNumber;
        DriverTag = driverTag;
        SentAtUtc = nowUtc;
    }

    public void Succeed(DateTimeOffset nowUtc)
    {
        Status = ControllerCommandStatus.Succeeded;
        CompletedAtUtc = nowUtc;
    }

    public void Fail(string reason, DateTimeOffset nowUtc)
    {
        Status = ControllerCommandStatus.Failed;
        FailureReason = reason.Length <= FailureReasonMaxLength ? reason : reason[..FailureReasonMaxLength];
        CompletedAtUtc = nowUtc;
    }
}
