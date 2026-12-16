using AccessControl.Application.Features.ControllerActivity.DTOs;
using AccessControl.Application.Features.Scps.DTOs;

namespace AccessControl.Application.Features.ControllerActivity.Ports;

public interface IControllerActivityRepository
{
    /// <summary>
    /// Inserts the batch in one save: every message, and every transaction not stored yet. A transaction is the same when
    /// the controller, serial and time match (serials restart after a 301, so the time is part of the key).
    /// </summary>
    Task<ControllerActivityRecordResultDto> AddNewAsync(ControllerActivityBatchDto batch, CancellationToken cancellationToken);

    /// <summary>One page, newest first; <paramref name="take"/> + 1 rows are read to know whether there is a next page.</summary>
    Task<IReadOnlyList<ControllerTransactionListItemDto>> ListTransactionsAsync(
        ControllerActivityFilterDto filter, int skip, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<DriverMessageListItemDto>> ListMessagesAsync(
        ControllerActivityFilterDto filter, int skip, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<ControllerActivityScpOptionDto>> ListScpOptionsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<TransactionTypeOptionDto>> ListTransactionTypesAsync(CancellationToken cancellationToken);

    /// <summary>The access points of these controllers as they are now, by controller and ACR number.</summary>
    Task<IReadOnlyDictionary<(Guid ScpId, short AcrNumber), AccessPointLabel>> ListAccessPointLabelsAsync(
        IReadOnlyCollection<Guid> scpIds, CancellationToken cancellationToken);

    /// <summary>Every published version of these controllers published at or before <paramref name="notAfterUtc"/>.</summary>
    Task<IReadOnlyList<PublishedSnapshotDto>> ListPublishedSnapshotsAsync(
        IReadOnlyCollection<Guid> scpIds, DateTimeOffset notAfterUtc, CancellationToken cancellationToken);
}
