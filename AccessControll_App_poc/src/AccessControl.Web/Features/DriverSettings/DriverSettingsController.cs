using AccessControl.Application.Features.DriverSettings;
using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Application.Features.DriverSettings.Interfaces;
using AccessControl.Application.Features.PendingScps.DTOs;
using AccessControl.Application.Features.PendingScps.Interfaces;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Results;
using AccessControl.Web.Controllers;
using AccessControl.Web.Features.DriverSettings.Models;
using AccessControl.Web.Features.PendingScps.Models;
using Microsoft.AspNetCore.Mvc;

namespace AccessControl.Web.Features.DriverSettings;

/// <summary>
/// Gateway driver: whether the Gateway runs, the settings it started the HID driver with (commands 11, 19, 12; spec
/// §5.3), the forms that change them (saved here, applied when the Gateway restarts), and the controllers that called
/// it but are not linked yet (Available controllers, spec §5.0 — actions on <see cref="PendingScps.PendingScpsController"/>).
/// </summary>
public sealed class DriverSettingsController(
    IDriverSettingsService driverSettingsService,
    IPendingScpService pendingScpService,
    TimeProvider timeProvider) : ModalFormController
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
        var settings = await driverSettingsService.GetSettingsAsync(cancellationToken);
        var pending = await pendingScpService.ListAsync(view, cancellationToken);
        var counts = await pendingScpService.CountAsync(cancellationToken);

        return View(new DriverSettingsViewModel(
            state, settings, nowUtc, new PendingScpListViewModel(pending.Value!, view, counts.Value!, nowUtc)));
    }

    [HttpGet]
    public async Task<IActionResult> EditSystem(CancellationToken cancellationToken) =>
        OpenForm(nameof(EditSystem), await driverSettingsService.GetSettingsAsync(cancellationToken), SystemFormViewModel.From);

    [HttpPost]
    public Task<IActionResult> EditSystem(SystemFormViewModel form, CancellationToken cancellationToken) =>
        SaveAsync(nameof(EditSystem), form,
            rowVersion => driverSettingsService.SaveSystemAsync(form.ToDto(), rowVersion, cancellationToken), cancellationToken);

    [HttpGet]
    public async Task<IActionResult> EditIdAssignment(CancellationToken cancellationToken) =>
        OpenForm(nameof(EditIdAssignment), await driverSettingsService.GetSettingsAsync(cancellationToken), IdAssignmentFormViewModel.From);

    [HttpPost]
    public Task<IActionResult> EditIdAssignment(IdAssignmentFormViewModel form, CancellationToken cancellationToken) =>
        SaveAsync(nameof(EditIdAssignment), form,
            rowVersion => driverSettingsService.SaveIdAssignmentAsync(form.ToDto(), rowVersion, cancellationToken), cancellationToken);

    [HttpGet]
    public async Task<IActionResult> EditChannel(CancellationToken cancellationToken) =>
        OpenForm(nameof(EditChannel), await driverSettingsService.GetSettingsAsync(cancellationToken), ChannelFormViewModel.From);

    [HttpPost]
    public Task<IActionResult> EditChannel(ChannelFormViewModel form, CancellationToken cancellationToken) =>
        SaveAsync(nameof(EditChannel), form,
            rowVersion => driverSettingsService.SaveChannelAsync(form.ToDto(), rowVersion, cancellationToken), cancellationToken);

    private IActionResult OpenForm(string action, DriverSettingsDto settings, Func<DriverCommandValues, DriverCommandFormViewModel> create)
    {
        var form = create(settings.Values);
        form.Settings = settings;
        form.RowVersion = settings.RowVersion is null ? null : Convert.ToBase64String(settings.RowVersion);
        return FormView(action, form);
    }

    /// <summary>
    /// An empty row version means the form was opened before anything was saved; the service then refuses the save if
    /// someone saved in the meantime. A malformed one is treated as a conflict.
    /// </summary>
    private async Task<IActionResult> SaveAsync(
        string action, DriverCommandFormViewModel form, Func<byte[]?, Task<Result>> save, CancellationToken cancellationToken)
    {
        var status = StatusCodes.Status422UnprocessableEntity;
        if (ModelState.IsValid)
        {
            byte[]? rowVersion = null;
            var readable = string.IsNullOrEmpty(form.RowVersion) || TryDecodeRowVersion(form.RowVersion, out rowVersion);
            var result = readable
                ? await save(rowVersion)
                : Result.Failure(DriverSettingsErrors.ConcurrencyConflict, DriverSettingsErrors.ConcurrencyConflictMessage);
            if (result.IsSuccess)
            {
                var missing = (await driverSettingsService.GetSettingsAsync(cancellationToken)).Saved.Missing;
                return Saved(
                    missing.Count == 0
                        ? "Saved. All three commands are filled in: restart the Gateway service to apply them."
                        : $"Saved. Still to fill in before the Gateway can start: command {string.Join(", command ", missing.Select(command => (int)command))}.",
                    Url.Action(nameof(Index))!);
            }

            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            if (result.ErrorCode == DriverSettingsErrors.ConcurrencyConflict)
            {
                status = StatusCodes.Status409Conflict;
            }
        }

        form.Settings = await driverSettingsService.GetSettingsAsync(cancellationToken);
        return FormView(action, form, status);
    }
}
