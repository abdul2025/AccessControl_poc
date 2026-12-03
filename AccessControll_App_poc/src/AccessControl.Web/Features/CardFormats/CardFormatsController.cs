using AccessControl.Application.Features.CardFormats;
using AccessControl.Application.Features.CardFormats.Interfaces;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Results;
using AccessControl.Web.Controllers;
using AccessControl.Web.Features.CardFormats.Models;
using Microsoft.AspNetCore.Mvc;

namespace AccessControl.Web.Features.CardFormats;

/// <summary>
/// System-wide card formats (step 5, spec §7.4). Saving changes the draft of every controller; a controller gets the
/// change (1102 + 115 cd_format) with its next published version.
/// </summary>
public sealed class CardFormatsController(ICardFormatService cardFormats) : ModalFormController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(new CardFormatListViewModel(
            await cardFormats.ListAsync(cancellationToken),
            await cardFormats.GetNextFreeNumberAsync(cancellationToken)));

    /// <param name="preset">A key from <see cref="CardFormatPresets"/>; empty = HID H10301 26-bit.</param>
    /// <param name="facilityCode">Pre-filled from a card read on the Card reads page.</param>
    /// <param name="custom">Start from an empty layout instead of a preset.</param>
    [HttpGet]
    public IActionResult Create(string? preset = null, int? facilityCode = null, bool custom = false)
    {
        var form = custom
            ? new CardFormatFormViewModel { Name = "Custom format", Bits = 26, CardNumberLength = 16 }
            : CardFormatFormViewModel.FromPreset(CardFormatPresets.Find(preset) ?? CardFormatPresets.H10301, facilityCode);
        return FormView(nameof(Create), form);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CardFormatFormViewModel form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return FormView(nameof(Create), form, StatusCodes.Status422UnprocessableEntity);
        }

        var result = await cardFormats.CreateAsync(form.ToDto(), cancellationToken);
        if (result.IsFailure)
        {
            AddError(result.ErrorCode!, result.ErrorMessage!);
            return FormView(nameof(Create), form, StatusFor(result.ErrorCode!));
        }

        return Saved("Card format added. Publish each controller to send it.", Url.Action(nameof(Index))!);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var result = await cardFormats.GetByIdAsync(id, cancellationToken);
        return result.IsSuccess ? FormView(nameof(Edit), CardFormatFormViewModel.From(result.Value!)) : NotFound();
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, CardFormatFormViewModel form, CancellationToken cancellationToken)
    {
        if (!TryDecodeRowVersion(form.RowVersion, out var rowVersion))
        {
            ModelState.AddModelError(string.Empty, CardFormatErrors.ConcurrencyConflictMessage);
        }

        // The number is shown in the title; it is not posted.
        var current = await cardFormats.GetByIdAsync(id, cancellationToken);
        if (current.IsFailure)
        {
            return NotFound();
        }

        form.Number = current.Value!.Number;
        if (!ModelState.IsValid)
        {
            return FormView(nameof(Edit), form, StatusCodes.Status422UnprocessableEntity);
        }

        var result = await cardFormats.UpdateAsync(id, form.ToDto(), rowVersion, cancellationToken);
        if (result.ErrorCode == CardFormatErrors.NotFound)
        {
            return NotFound();
        }

        if (result.IsFailure)
        {
            AddError(result.ErrorCode!, result.ErrorMessage!);
            return FormView(nameof(Edit), form, StatusFor(result.ErrorCode!));
        }

        return Saved("Card format updated. Publish each controller to send it.", Url.Action(nameof(Index))!);
    }

    [HttpGet]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await cardFormats.GetByIdAsync(id, cancellationToken);
        return result.IsSuccess ? FormView(nameof(Delete), new CardFormatDeleteViewModel(result.Value!)) : NotFound();
    }

    [HttpPost]
    [ActionName(nameof(Delete))]
    public async Task<IActionResult> DeleteConfirmed(Guid id, string? rowVersion, CancellationToken cancellationToken)
    {
        Result result = TryDecodeRowVersion(rowVersion, out var expectedRowVersion)
            ? await cardFormats.DeleteAsync(id, expectedRowVersion, cancellationToken)
            : Result.Failure(CardFormatErrors.ConcurrencyConflict, CardFormatErrors.ConcurrencyConflictMessage);

        if (result.ErrorCode == CardFormatErrors.NotFound)
        {
            return NotFound();
        }

        if (result.IsFailure)
        {
            TempData[ErrorMessageKey] = result.ErrorMessage;
            if (!IsModalRequest)
            {
                return RedirectToAction(nameof(Delete), new { id });
            }

            var current = await cardFormats.GetByIdAsync(id, cancellationToken);
            return current.IsSuccess
                ? FormView(nameof(Delete), new CardFormatDeleteViewModel(current.Value!), StatusCodes.Status409Conflict)
                : NotFound();
        }

        return Saved("Card format removed. Publish each controller to disable it there.", Url.Action(nameof(Index))!);
    }

    private static int StatusFor(string errorCode) => errorCode switch
    {
        CardFormatErrors.ConcurrencyConflict or CardFormatErrors.DuplicateName or CardFormatErrors.NoFreeNumber
            => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status422UnprocessableEntity,
    };

    private void AddError(string errorCode, string errorMessage) =>
        ModelState.AddModelError(errorCode == CardFormatErrors.DuplicateName ? nameof(CardFormatFormViewModel.Name) : string.Empty, errorMessage);
}
