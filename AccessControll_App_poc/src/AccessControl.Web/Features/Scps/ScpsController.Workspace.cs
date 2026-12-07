using AccessControl.Application.Features.ControllerCommands;
using AccessControl.Application.Features.Scps;
using AccessControl.Domain.Common.Results;
using AccessControl.Web.Features.Scps.Models;
using Microsoft.AspNetCore.Mvc;

namespace AccessControl.Web.Features.Scps;

/// <summary>
/// The hardware workspace (step 4c): one page per controller with views for the system map, boards, readers, doors,
/// enclosure &amp; power, inputs &amp; relays, review &amp; publish and live status. Adding and editing still use the
/// existing modal forms, which return here after saving.
/// </summary>
public sealed partial class ScpsController
{
    [HttpGet("Scps/{id:guid}/Hardware")]
    public async Task<IActionResult> Workspace(Guid id, string? view, CancellationToken cancellationToken)
    {
        var result = await scpService.GetWorkspaceAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            return NotFound();
        }

        var normalized = WorkspaceViews.Normalize(view);
        var commands = normalized == WorkspaceViews.Readers ? await commandService.ListRecentReaderLinkingAsync(id, cancellationToken) : null;
        return View(nameof(Workspace), new ScpWorkspaceViewModel(result.Value!, normalized, commands));
    }

    /// <summary>
    /// Queue OSDP Secure Channel linking for a reader (308 mode 29 on its ACR; <paramref name="start"/> false = abort,
    /// mode 30). Operational, not part of the configuration: the Gateway sends it when the controller is online
    /// (spec §3.7 rule 9, §7.1).
    /// </summary>
    [HttpPost("Scps/{id:guid}/Hardware/Readers/{readerId:guid}/Link")]
    public async Task<IActionResult> LinkReader(Guid id, Guid readerId, bool start, CancellationToken cancellationToken)
    {
        var result = await commandService.RequestReaderLinkingAsync(id, readerId, start, cancellationToken);
        if (result.ErrorCode == ControllerCommandErrors.NotFound)
        {
            return NotFound();
        }

        if (result.IsFailure)
        {
            TempData[ErrorMessageKey] = result.ErrorMessage;
        }
        else
        {
            TempData[StatusMessageKey] = start
                ? "Linking requested. The Gateway sends it as soon as the controller is online (within 5 minutes, or it is cancelled). The reader must be powered and wired."
                : "Abort requested. The Gateway sends it as soon as the controller is online.";
        }

        return RedirectToAction(nameof(Workspace), new { id, view = WorkspaceViews.Readers });
    }

    /// <summary>Just the current view's content, for the live refresh of the Status view (hardware-workspace.js).</summary>
    [HttpGet("Scps/{id:guid}/Hardware/View")]
    public async Task<IActionResult> WorkspaceView(Guid id, string? view, CancellationToken cancellationToken)
    {
        var result = await scpService.GetWorkspaceAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            return NotFound();
        }

        var model = new ScpWorkspaceViewModel(result.Value!, WorkspaceViews.Normalize(view));
        return PartialView(model.PartialName, model);
    }

    /// <summary>Monitor (or stop monitoring) TAMPER / AC FAIL / BATT FAIL of one board.</summary>
    [HttpPost("Scps/{id:guid}/Hardware/Power/{sioId:guid}")]
    public async Task<IActionResult> SetEnclosureMonitoring(Guid id, Guid sioId, bool monitored, string? rowVersion, CancellationToken cancellationToken)
    {
        Result result = TryDecodeRowVersion(rowVersion, out var expected)
            ? await scpService.SetEnclosureMonitoringAsync(id, sioId, monitored, expected, cancellationToken)
            : Result.Failure(ScpErrors.ConcurrencyConflict, ScpErrors.ConcurrencyConflictMessage);

        if (result.ErrorCode is ScpErrors.NotFound or ScpErrors.SioNotFound)
        {
            return NotFound();
        }

        if (result.IsFailure)
        {
            TempData[ErrorMessageKey] = result.ErrorMessage;
        }
        else
        {
            TempData[StatusMessageKey] = monitored
                ? "Tamper, AC fail and battery fail are now monitored on this board (draft — publish to apply)."
                : "Tamper, AC fail and battery fail are no longer monitored on this board (draft — publish to apply).";
        }

        return RedirectToAction(nameof(Workspace), new { id, view = WorkspaceViews.Power });
    }
}
