using AccessControl.Application.Features.CardReads;
using AccessControl.Application.Features.CardReads.Interfaces;
using AccessControl.Web.Features.CardReads.Models;
using Microsoft.AspNetCore.Mvc;

namespace AccessControl.Web.Features.CardReads;

/// <summary>
/// Every card presented at a controller's readers, newest first (spec §7.4): the raw bits while no format matches, the
/// decoded card and the controller's decision once one does. Refreshes itself every few seconds.
/// </summary>
public sealed class CardReadsController(ICardReadService cardReads) : Controller
{
    private const int DefaultTake = 50;

    [HttpGet]
    public async Task<IActionResult> Index(Guid? scpId = null, int take = DefaultTake, CancellationToken cancellationToken = default) =>
        View(await BuildAsync(scpId, take, cancellationToken));

    /// <summary>The list alone, for the page's live refresh.</summary>
    [HttpGet]
    public async Task<IActionResult> List(Guid? scpId = null, int take = DefaultTake, CancellationToken cancellationToken = default) =>
        PartialView("_CardReadList", await BuildAsync(scpId, take, cancellationToken));

    private async Task<CardReadListViewModel> BuildAsync(Guid? scpId, int take, CancellationToken cancellationToken)
    {
        take = Math.Clamp(take, 1, CardReadService.MaxTake);
        return new CardReadListViewModel(
            await cardReads.ListRecentAsync(scpId, take, cancellationToken),
            await cardReads.ListScpOptionsAsync(cancellationToken),
            scpId,
            take);
    }
}
