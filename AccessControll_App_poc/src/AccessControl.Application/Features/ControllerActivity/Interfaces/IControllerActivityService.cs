using AccessControl.Application.Features.ControllerActivity.DTOs;

namespace AccessControl.Application.Features.ControllerActivity.Interfaces;

/// <summary>
/// The controller activity log (docs/plans/step-9a-part1-controller-activity-log.md): every transaction and every other
/// driver reply, written by the Gateway, read by the Web's Activity page and Gateway driver page.
/// </summary>
public interface IControllerActivityService
{
    /// <summary>Gateway: stores one batch of the activity queue; transactions already stored are skipped.</summary>
    Task<ControllerActivityRecordResultDto> RecordAsync(ControllerActivityBatchDto batch, CancellationToken cancellationToken);

    Task<ControllerActivityPageDto<ControllerTransactionListItemDto>> ListTransactionsAsync(
        ControllerActivityFilterDto filter, CancellationToken cancellationToken);

    Task<ControllerActivityPageDto<DriverMessageListItemDto>> ListMessagesAsync(
        ControllerActivityFilterDto filter, CancellationToken cancellationToken);

    /// <summary>The latest messages of every kind except status replies, newest first.</summary>
    Task<IReadOnlyList<DriverMessageListItemDto>> ListLatestMessagesAsync(int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<ControllerActivityScpOptionDto>> ListScpOptionsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<TransactionTypeOptionDto>> ListTransactionTypesAsync(CancellationToken cancellationToken);
}
