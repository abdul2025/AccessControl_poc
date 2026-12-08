using AccessControl.Domain.Enums.ControllerActivity;

namespace AccessControl.Application.Features.ControllerActivity.DTOs;

/// <summary>
/// A controller transaction as the driver reported it (docs/plans/step-9a-part1-controller-activity-log.md §3.1).
/// <see cref="ScpId"/> is the controller record it came from, resolved by the Gateway when it arrived; <c>null</c> only
/// when the driver SCP ID was not an accepted controller. <see cref="Detail"/> is the type's body as JSON, with the
/// wrapper's field names.
/// </summary>
public sealed record ControllerTransactionDto(
    Guid? ScpId,
    int DriverScpNumber,
    int TransactionSerial,
    DateTimeOffset OccurredAtUtc,
    DateTimeOffset ReceivedAtUtc,
    short SourceType,
    short SourceNumber,
    short TransactionType,
    string? TransactionTypeName,
    short TransactionCode,
    string? Detail);

/// <summary>
/// Any other driver reply, or a note the Gateway makes about the driver or a controller (plan §3.2).
/// <see cref="ReplyType"/> is HID's reply type number; <c>null</c> for the Gateway's own notes.
/// </summary>
public sealed record DriverMessageDto(
    Guid? ScpId,
    int? DriverScpNumber,
    DateTimeOffset ReceivedAtUtc,
    DriverMessageKind Kind,
    int? ReplyType,
    string? ReplyTypeName,
    bool IsProblem,
    string Summary,
    string? Detail);

/// <summary>One batch from the Gateway's activity queue.</summary>
public sealed record ControllerActivityBatchDto(
    IReadOnlyList<ControllerTransactionDto> Transactions,
    IReadOnlyList<DriverMessageDto> Messages);

/// <param name="TransactionsSkipped">Transactions already stored (re-reported after a reconnect).</param>
public sealed record ControllerActivityRecordResultDto(int TransactionsAdded, int TransactionsSkipped, int MessagesAdded);

/// <summary>
/// Filters of the Activity page. Times are UTC. <see cref="TransactionType"/> applies to transactions, <see cref="Kind"/>
/// and <see cref="ProblemsOnly"/> to messages; status replies are left out unless <see cref="IncludeStatusReplies"/>
/// (they follow every hardware change and would drown the rest).
/// </summary>
public sealed record ControllerActivityFilterDto(
    Guid? ScpId = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    short? TransactionType = null,
    DriverMessageKind? Kind = null,
    bool ProblemsOnly = false,
    bool IncludeStatusReplies = false,
    int Page = 1,
    int PageSize = ControllerActivityFilterDto.DefaultPageSize,
    TransactionSourceGroup? SourceGroup = null)
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;
}

/// <param name="Source">Readable source ("Input 12 · 'IN 5' — SIO 1 …"), read through the configuration version published
/// when the transaction was received (<see cref="LabelVersion"/>); filled by the service, not stored.</param>
/// <param name="Meaning">Meaning of the code where HID documents one (type 7 change of state).</param>
public sealed record ControllerTransactionListItemDto(
    long Id,
    string? ScpName,
    short? ScpNumber,
    ControllerTransactionDto Transaction,
    string? Source = null,
    string? Meaning = null,
    int? LabelVersion = null);

/// <summary>One published configuration version of a controller, for reading transaction sources back.</summary>
public sealed record PublishedSnapshotDto(Guid ScpId, int Version, DateTimeOffset PublishedAtUtc, string SnapshotJson);

public sealed record DriverMessageListItemDto(long Id, string? ScpName, short? ScpNumber, DriverMessageDto Message);

/// <summary>One page, newest first. <see cref="HasMore"/> instead of a total count: the tables only grow.</summary>
public sealed record ControllerActivityPageDto<T>(IReadOnlyList<T> Items, int Page, int PageSize, bool HasMore);

public sealed record ControllerActivityScpOptionDto(Guid Id, string Name, short ScpNumber);

/// <summary>A transaction type that occurs in the stored rows, for the type filter.</summary>
public sealed record TransactionTypeOptionDto(short TransactionType, string? Name);
