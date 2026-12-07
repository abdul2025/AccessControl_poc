using AccessControl.Application.Features.CardReads;
using AccessControl.Application.Features.CardReads.Interfaces;
using AccessControl.Application.Features.ControllerCommands;
using AccessControl.Application.Features.ControllerCommands.DTOs;
using AccessControl.Application.Features.ControllerCommands.Interfaces;
using AccessControl.Web.Authorization;
using AccessControl.Web.Controllers;
using AccessControl.Web.Features.CardReads.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AccessControl.Web.Features.CardReads;

/// <summary>
/// Every card presented at a controller's readers, newest first (spec §7.4): the raw bits while no format matches, the
/// decoded card and the controller's decision once one does. Refreshes itself every few seconds. A card read can also
/// be simulated from here (342 / 331, docs/plans/simulate-card-read.md) to test without a physical card.
/// </summary>
public sealed class CardReadsController(ICardReadService cardReads, IControllerCommandService commands) : ModalFormController
{
    private const int DefaultTake = 50;

    [HttpGet]
    public async Task<IActionResult> Index(Guid? scpId = null, int take = DefaultTake, CancellationToken cancellationToken = default) =>
        View(await BuildAsync(scpId, take, cancellationToken));

    /// <summary>The list alone, for the page's live refresh.</summary>
    [HttpGet]
    public async Task<IActionResult> List(Guid? scpId = null, int take = DefaultTake, CancellationToken cancellationToken = default) =>
        PartialView("_CardReadList", await BuildAsync(scpId, take, cancellationToken));

    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.HardwareConfiguration)]
    public async Task<IActionResult> Simulate(Guid scpId, CancellationToken cancellationToken)
    {
        var options = await commands.GetSimulationOptionsAsync(scpId, cancellationToken);
        return options.IsSuccess ? FormView(nameof(Simulate), SimulateCardReadViewModel.For(options.Value!)) : NotFound();
    }

    /// <summary>
    /// Queues the simulated read in the command outbox; the Gateway sends it when the controller is online, and the
    /// controller's answer (3:x / 5:x / 6:x) appears in the list like a real read.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.HardwareConfiguration)]
    public async Task<IActionResult> Simulate(SimulateCardReadViewModel form, CancellationToken cancellationToken)
    {
        var options = await commands.GetSimulationOptionsAsync(form.ScpId, cancellationToken);
        if (options.IsFailure)
        {
            return NotFound();
        }

        form.Options = options.Value;
        if (!ModelState.IsValid)
        {
            return FormView(nameof(Simulate), form, StatusCodes.Status422UnprocessableEntity);
        }

        var result = await commands.RequestSimulatedCardReadAsync(form.ScpId, form.ToDto(), cancellationToken);
        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            return FormView(nameof(Simulate), form,
                result.ErrorCode == ControllerCommandErrors.AlreadyOpen ? StatusCodes.Status409Conflict : StatusCodes.Status422UnprocessableEntity);
        }

        return Saved(
            $"Simulated card read queued ({result.Value}). The Gateway sends it within a few seconds; the controller's answer appears below.",
            Url.Action(nameof(Index), new { scpId = form.ScpId })!);
    }

    private async Task<CardReadListViewModel> BuildAsync(Guid? scpId, int take, CancellationToken cancellationToken)
    {
        take = Math.Clamp(take, 1, CardReadService.MaxTake);
        IReadOnlyList<ControllerCommandDto> simulations = scpId is { } id
            ? await commands.ListRecentSimulatedReadsAsync(id, cancellationToken)
            : [];
        return new CardReadListViewModel(
            await cardReads.ListRecentAsync(scpId, take, cancellationToken),
            await cardReads.ListScpOptionsAsync(cancellationToken),
            scpId,
            take,
            simulations);
    }
}
