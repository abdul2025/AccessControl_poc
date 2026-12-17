using AccessControl.Application.Features.ControllerActivity.DTOs;
using AccessControl.Application.Features.ControllerActivity.Interfaces;
using AccessControl.Application.Features.ControllerActivity.Ports;
using AccessControl.Application.Features.Scps;
using AccessControl.Application.Features.Scps.DTOs;

namespace AccessControl.Application.Features.ControllerActivity;

/// <inheritdoc cref="IControllerActivityService"/>
public sealed class ControllerActivityService(IControllerActivityRepository repository) : IControllerActivityService
{
    public const int MaxLatest = 100;

    public Task<ControllerActivityRecordResultDto> RecordAsync(ControllerActivityBatchDto batch, CancellationToken cancellationToken) =>
        batch.Transactions.Count == 0 && batch.Messages.Count == 0
            ? Task.FromResult(new ControllerActivityRecordResultDto(0, 0, 0))
            : repository.AddNewAsync(batch, cancellationToken);

    public async Task<ControllerActivityPageDto<ControllerTransactionListItemDto>> ListTransactionsAsync(
        ControllerActivityFilterDto filter, CancellationToken cancellationToken)
    {
        var (page, pageSize) = Paging(filter);
        var rows = await repository.ListTransactionsAsync(filter, (page - 1) * pageSize, pageSize + 1, cancellationToken);
        var items = await DescribeAsync(rows.Take(pageSize).ToList(), cancellationToken);
        return new ControllerActivityPageDto<ControllerTransactionListItemDto>(items, page, pageSize, rows.Count > pageSize);
    }

    /// <summary>
    /// Adds the readable source and code meaning. A source number is read through the controller's configuration as
    /// published when the transaction was received (<see cref="PublishedConfigurationHistory"/>). Rows of unlinked
    /// controllers keep the plain type + number.
    /// </summary>
    private async Task<IReadOnlyList<ControllerTransactionListItemDto>> DescribeAsync(
        List<ControllerTransactionListItemDto> items, CancellationToken cancellationToken)
    {
        var linked = items.Where(item => item.Transaction.ScpId is not null).ToList();
        var versions = linked.Count == 0
            ? []
            : await repository.ListPublishedSnapshotsAsync(
                linked.Select(item => item.Transaction.ScpId!.Value).Distinct().ToList(),
                linked.Max(item => item.Transaction.ReceivedAtUtc),
                cancellationToken);
        var history = new PublishedConfigurationHistory(versions);
        var labels = linked.Any(item => TransactionSources.IsAccessPoint(item.Transaction.SourceType))
            ? await repository.ListAccessPointLabelsAsync(history.ScpIds, cancellationToken)
            : new Dictionary<(Guid ScpId, short AcrNumber), AccessPointLabel>();

        // The generated name is the current one. It is left out when the number had another access point at that time.
        string WithCode(string source, Guid? scpId, short sourceType, short sourceNumber) =>
            scpId is { } id && TransactionSources.IsAccessPoint(sourceType)
                && labels.TryGetValue((id, sourceNumber), out var label)
                && source.Contains($"'{label.Name}'", StringComparison.Ordinal)
                ? $"{source} · {label.Code}"
                : source;

        return items.Select(item =>
        {
            var transaction = item.Transaction;
            var version = 0;
            var snapshot = transaction.ScpId is { } scpId ? history.At(scpId, transaction.ReceivedAtUtc, out version) : null;
            return item with
            {
                Source = WithCode(
                    TransactionSources.Describe(transaction.SourceType, transaction.SourceNumber, snapshot),
                    transaction.ScpId,
                    transaction.SourceType,
                    transaction.SourceNumber),
                Meaning = TransactionSources.Meaning(transaction.TransactionType, transaction.TransactionCode, transaction.SourceType),
                LabelVersion = snapshot is null ? null : version,
            };
        }).ToList();
    }

    public async Task<ControllerActivityPageDto<DriverMessageListItemDto>> ListMessagesAsync(
        ControllerActivityFilterDto filter, CancellationToken cancellationToken)
    {
        var (page, pageSize) = Paging(filter);
        var rows = await repository.ListMessagesAsync(filter, (page - 1) * pageSize, pageSize + 1, cancellationToken);
        return new ControllerActivityPageDto<DriverMessageListItemDto>(rows.Take(pageSize).ToList(), page, pageSize, rows.Count > pageSize);
    }

    public Task<IReadOnlyList<DriverMessageListItemDto>> ListLatestMessagesAsync(int take, CancellationToken cancellationToken) =>
        repository.ListMessagesAsync(new ControllerActivityFilterDto(), 0, Math.Clamp(take, 1, MaxLatest), cancellationToken);

    public Task<IReadOnlyList<ControllerActivityScpOptionDto>> ListScpOptionsAsync(CancellationToken cancellationToken) =>
        repository.ListScpOptionsAsync(cancellationToken);

    public Task<IReadOnlyList<TransactionTypeOptionDto>> ListTransactionTypesAsync(CancellationToken cancellationToken) =>
        repository.ListTransactionTypesAsync(cancellationToken);

    private static (int Page, int PageSize) Paging(ControllerActivityFilterDto filter) =>
        (Math.Max(filter.Page, 1), Math.Clamp(filter.PageSize, 1, ControllerActivityFilterDto.MaxPageSize));
}
