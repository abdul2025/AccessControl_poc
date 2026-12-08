using AccessControl.Application.Features.ControllerActivity.Interfaces;
using AccessControl.Web.Features.ControllerActivity.Models;
using Microsoft.AspNetCore.Mvc;

namespace AccessControl.Web.Features.ControllerActivity;

/// <summary>
/// The controller activity log (docs/plans/step-9a-part1-controller-activity-log.md §3.7), read-only: every transaction a
/// controller reported, and every other driver reply plus the Gateway's own notes (connections, acceptance, command
/// statuses and NAKs, unanswered commands, driver start / stop). The first page refreshes itself every few seconds.
/// </summary>
public sealed class ControllerActivityController(IControllerActivityService activity) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ActivityQueryViewModel query, CancellationToken cancellationToken) =>
        View(await BuildAsync(query, cancellationToken));

    /// <summary>The current tab's list alone, for the page's live refresh.</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] ActivityQueryViewModel query, CancellationToken cancellationToken)
    {
        var model = await BuildAsync(query, cancellationToken);
        return PartialView(model.IsTransactionsTab ? "_TransactionList" : "_MessageList", model);
    }

    private async Task<ControllerActivityViewModel> BuildAsync(ActivityQueryViewModel query, CancellationToken cancellationToken)
    {
        var filter = query.ToFilter();
        var scps = await activity.ListScpOptionsAsync(cancellationToken);
        var types = await activity.ListTransactionTypesAsync(cancellationToken);

        return query.CurrentTab == ActivityTabs.Transactions
            ? new ControllerActivityViewModel(query, scps, types, await activity.ListTransactionsAsync(filter, cancellationToken), null)
            : new ControllerActivityViewModel(query, scps, types, null, await activity.ListMessagesAsync(filter, cancellationToken));
    }
}
