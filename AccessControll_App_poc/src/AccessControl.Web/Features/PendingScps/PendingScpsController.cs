using AccessControl.Application.Features.PendingScps;
using AccessControl.Application.Features.PendingScps.DTOs;
using AccessControl.Application.Features.PendingScps.Interfaces;
using AccessControl.Web.Controllers;
using AccessControl.Web.Features.DriverSettings;
using AccessControl.Web.Features.PendingScps.Models;
using AccessControl.Web.Features.Scps;
using Microsoft.AspNetCore.Mvc;

namespace AccessControl.Web.Features.PendingScps;

/// <summary>
/// Available controllers (spec §5.0): physical IP Client controllers that called the Gateway with a serial no controller
/// record carries. The user creates a controller from one (serial pre-filled), links one to an existing record, or
/// rejects it. Nothing is sent to hardware from here — the Gateway acts on the controller's next call-in. The list is
/// a section of the Gateway driver page (<see cref="DriverSettingsController"/>); this controller owns its actions.
/// </summary>
public sealed class PendingScpsController(IPendingScpService pendingScpService) : ModalFormController
{
    /// <summary>The list moved to the Gateway driver page; old links and bookmarks land on its section.</summary>
    [HttpGet]
    public IActionResult Index(PendingScpView view = PendingScpView.Available) => RedirectToList(view);

    [HttpGet]
    public async Task<IActionResult> Link(Guid id, CancellationToken cancellationToken)
    {
        var form = await LoadLinkFormAsync(id, new LinkFormViewModel(), cancellationToken);
        return form is null ? NotFound() : FormView(nameof(Link), form);
    }

    [HttpPost]
    public async Task<IActionResult> Link(Guid id, LinkFormViewModel form, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await pendingScpService.LinkAsync(id, form.ScpId!.Value, cancellationToken);
            if (result.IsSuccess)
            {
                return Saved(
                    "Linked. The Gateway accepts this controller on its next call-in (within about a minute) and programs its SCP number.",
                    Url.Action(nameof(ScpsController.Details), "Scps", new { id = result.Value })!);
            }

            ModelState.AddModelError(
                result.ErrorCode is PendingScpErrors.SerialTaken or PendingScpErrors.ScpNotFound ? nameof(LinkFormViewModel.ScpId) : string.Empty,
                result.ErrorMessage!);
            Response.StatusCode = result.ErrorCode == PendingScpErrors.NotFound ? StatusCodes.Status404NotFound : StatusCodes.Status409Conflict;
        }

        var reloaded = await LoadLinkFormAsync(id, form, cancellationToken);
        return reloaded is null
            ? NotFound()
            : FormView(nameof(Link), reloaded, Response.StatusCode == StatusCodes.Status200OK ? StatusCodes.Status422UnprocessableEntity : Response.StatusCode);
    }

    [HttpPost]
    public async Task<IActionResult> Reject(Guid id, CancellationToken cancellationToken)
    {
        var result = await pendingScpService.RejectAsync(id, cancellationToken);
        TempData[result.IsSuccess ? StatusMessageKey : ErrorMessageKey] = result.IsSuccess
            ? "Rejected. The Gateway ignores this controller until you restore it."
            : result.ErrorMessage;
        return RedirectToList(PendingScpView.Available);
    }

    [HttpPost]
    public async Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken)
    {
        var result = await pendingScpService.RestoreAsync(id, cancellationToken);
        TempData[result.IsSuccess ? StatusMessageKey : ErrorMessageKey] = result.IsSuccess
            ? "Restored to the available controllers."
            : result.ErrorMessage;
        return RedirectToList(PendingScpView.Rejected);
    }

    private RedirectToActionResult RedirectToList(PendingScpView view) =>
        RedirectToAction(
            nameof(DriverSettingsController.Index),
            "DriverSettings",
            view == PendingScpView.Available ? null : new { view },
            DriverSettingsController.AvailableControllersFragment);

    private async Task<LinkFormViewModel?> LoadLinkFormAsync(Guid id, LinkFormViewModel form, CancellationToken cancellationToken)
    {
        var pending = await pendingScpService.GetByIdAsync(id, cancellationToken);
        if (pending.IsFailure)
        {
            return null;
        }

        form.Pending = pending.Value!;
        form.Candidates = (await pendingScpService.ListLinkCandidatesAsync(cancellationToken)).Value!;
        return form;
    }
}
