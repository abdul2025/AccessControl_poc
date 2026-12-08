using AccessControl.Application.Features.ControllerActivity.Interfaces;
using AccessControl.Application.Features.DriverSettings.Interfaces;
using AccessControl.Application.Features.PendingScps.DTOs;
using AccessControl.Application.Features.PendingScps.Interfaces;
using AccessControl.Web.Features.DriverSettings.Models;
using AccessControl.Web.Features.PendingScps.Models;
using Microsoft.AspNetCore.Mvc;

namespace AccessControl.Web.Features.DriverSettings;

/// <summary>
/// Gateway driver: whether the Gateway runs, the settings it started the HID driver with (commands 11, 19, 12; spec
/// §5.3; read-only — configured in the Gateway's appsettings.json), and the controllers that called it but are not
/// linked yet (Available controllers, spec §5.0 — actions on <see cref="PendingScps.PendingScpsController"/>).
/// </summary>
public sealed class DriverSettingsController(
    IDriverSettingsService driverSettingsService,
    IPendingScpService pendingScpService,
    IControllerActivityService activityService,
    TimeProvider timeProvider) : Controller
{
    /// <summary>Anchor of the Available controllers section, used by its filter and by the redirects after an action.</summary>
    public const string AvailableControllersFragment = "available-controllers";

    [HttpGet]
    public async Task<IActionResult> Index(PendingScpView view = PendingScpView.Available, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(view))
        {
            view = PendingScpView.Available;
        }

        var nowUtc = timeProvider.GetUtcNow();
        var state = await driverSettingsService.GetStateAsync(cancellationToken);
        var pending = await pendingScpService.ListAsync(view, cancellationToken);
        var counts = await pendingScpService.CountAsync(cancellationToken);
        var latestMessages = await activityService.ListLatestMessagesAsync(DriverSettingsViewModel.LatestMessageCount, cancellationToken);

        return View(new DriverSettingsViewModel(
            state, nowUtc, new PendingScpListViewModel(pending.Value!, view, counts.Value!, nowUtc), latestMessages));
    }
}
