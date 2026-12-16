using AccessControl.Application.Features.Cities;
using AccessControl.Application.Features.Cities.DTOs;
using AccessControl.Application.Features.Cities.Interfaces;
using AccessControl.Domain.Common.Results;
using AccessControl.Web.Authorization;
using AccessControl.Web.Controllers;
using AccessControl.Web.Features.Cities.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AccessControl.Web.Features.Cities;

[Authorize(Policy = AuthorizationPolicies.LocationConfiguration)]
public sealed class CitiesController(ICityService cityService) : ModalFormController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var list = await cityService.ListAsync(cancellationToken);
        return View(list.Value!);
    }

    [HttpGet]
    public IActionResult Create() => FormView(nameof(Create), new CityFormViewModel());

    [HttpPost]
    public async Task<IActionResult> Create(CityFormViewModel form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return FormView(nameof(Create), form, StatusCodes.Status422UnprocessableEntity);
        }

        var result = await cityService.CreateAsync(
            new CreateCityDto(form.Code, form.Name),
            cancellationToken);

        if (result.IsFailure)
        {
            AddError(result.ErrorCode!, result.ErrorMessage!);
            return FormView(nameof(Create), form, StatusFor(result.ErrorCode!));
        }

        return Saved("City created.", ModalReturnUrl ?? Url.Action(nameof(Index))!);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var result = await cityService.GetByIdAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            return NotFound();
        }

        var city = result.Value!;
        return FormView(nameof(Edit), new CityFormViewModel
        {
            Code = city.Code,
            Name = city.Name,
            RowVersion = Convert.ToBase64String(city.RowVersion),
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, CityFormViewModel form, CancellationToken cancellationToken)
    {
        if (!TryDecodeRowVersion(form.RowVersion, out var rowVersion))
        {
            ModelState.AddModelError(string.Empty, CityErrors.ConcurrencyConflictMessage);
        }

        if (!ModelState.IsValid)
        {
            return FormView(nameof(Edit), form, StatusCodes.Status422UnprocessableEntity);
        }

        var result = await cityService.UpdateAsync(
            id,
            new UpdateCityDto(form.Code, form.Name, rowVersion),
            cancellationToken);

        if (result.ErrorCode == CityErrors.NotFound)
        {
            return NotFound();
        }

        if (result.IsFailure)
        {
            AddError(result.ErrorCode!, result.ErrorMessage!);
            return FormView(nameof(Edit), form, StatusFor(result.ErrorCode!));
        }

        return Saved("City updated.", ModalReturnUrl ?? Url.Action(nameof(Index))!);
    }

    [HttpGet]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await cityService.GetByIdAsync(id, cancellationToken);
        return result.IsSuccess ? FormView(nameof(Delete), result.Value!) : NotFound();
    }

    [HttpPost]
    [ActionName(nameof(Delete))]
    public async Task<IActionResult> DeleteConfirmed(Guid id, string? rowVersion, CancellationToken cancellationToken)
    {
        Result result = TryDecodeRowVersion(rowVersion, out var expectedRowVersion)
            ? await cityService.DeleteAsync(id, expectedRowVersion, cancellationToken)
            : Result.Failure(CityErrors.ConcurrencyConflict, CityErrors.ConcurrencyConflictMessage);

        if (result.IsSuccess)
        {
            return Saved("City deleted.", Url.Action(nameof(Index))!);
        }

        // Re-render the confirmation with the current values and row version.
        var current = await cityService.GetByIdAsync(id, cancellationToken);
        if (current.IsFailure)
        {
            return NotFound();
        }

        ModelState.AddModelError(string.Empty, result.ErrorMessage!);
        return FormView(nameof(Delete), current.Value!, StatusCodes.Status409Conflict);
    }

    private static int StatusFor(string errorCode) => errorCode == CityErrors.Validation
        ? StatusCodes.Status422UnprocessableEntity
        : StatusCodes.Status409Conflict;

    /// <summary>Shows the error next to the field it is about, or in the form summary.</summary>
    private void AddError(string errorCode, string errorMessage)
    {
        var key = errorCode switch
        {
            CityErrors.DuplicateCode => nameof(CityFormViewModel.Code),
            CityErrors.DuplicateName => nameof(CityFormViewModel.Name),
            _ => string.Empty,
        };

        ModelState.AddModelError(key, errorMessage);
    }
}
