using AccessControl.Application.Features.Organizations;
using AccessControl.Application.Features.Organizations.DTOs;
using AccessControl.Application.Features.Organizations.Interfaces;
using AccessControl.Domain.Common.Results;
using AccessControl.Web.Authorization;
using AccessControl.Web.Controllers;
using AccessControl.Web.Features.Organizations.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AccessControl.Web.Features.Organizations;

[Authorize(Policy = AuthorizationPolicies.LocationConfiguration)]
public sealed class OrganizationsController(IOrganizationService organizationService) : ModalFormController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var list = await organizationService.ListAsync(cancellationToken);
        return View(list.Value!);
    }

    [HttpGet]
    public IActionResult Create() => FormView(nameof(Create), new OrganizationFormViewModel());

    [HttpPost]
    public async Task<IActionResult> Create(OrganizationFormViewModel form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return FormView(nameof(Create), form, StatusCodes.Status422UnprocessableEntity);
        }

        var result = await organizationService.CreateAsync(
            new CreateOrganizationDto(form.Code, form.Name, form.Description),
            cancellationToken);

        if (result.IsFailure)
        {
            AddError(result.ErrorCode!, result.ErrorMessage!);
            return FormView(nameof(Create), form, StatusFor(result.ErrorCode!));
        }

        return Saved("Organization created.", ModalReturnUrl ?? Url.Action(nameof(Index))!);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var result = await organizationService.GetByIdAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            return NotFound();
        }

        var organization = result.Value!;
        return FormView(nameof(Edit), new OrganizationFormViewModel
        {
            Code = organization.Code,
            Name = organization.Name,
            Description = organization.Description,
            RowVersion = Convert.ToBase64String(organization.RowVersion),
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, OrganizationFormViewModel form, CancellationToken cancellationToken)
    {
        if (!TryDecodeRowVersion(form.RowVersion, out var rowVersion))
        {
            ModelState.AddModelError(string.Empty, OrganizationErrors.ConcurrencyConflictMessage);
        }

        if (!ModelState.IsValid)
        {
            return FormView(nameof(Edit), form, StatusCodes.Status422UnprocessableEntity);
        }

        var result = await organizationService.UpdateAsync(
            id,
            new UpdateOrganizationDto(form.Code, form.Name, form.Description, rowVersion),
            cancellationToken);

        if (result.ErrorCode == OrganizationErrors.NotFound)
        {
            return NotFound();
        }

        if (result.IsFailure)
        {
            AddError(result.ErrorCode!, result.ErrorMessage!);
            return FormView(nameof(Edit), form, StatusFor(result.ErrorCode!));
        }

        return Saved("Organization updated.", ModalReturnUrl ?? Url.Action(nameof(Index))!);
    }

    [HttpGet]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await organizationService.GetByIdAsync(id, cancellationToken);
        return result.IsSuccess ? FormView(nameof(Delete), result.Value!) : NotFound();
    }

    [HttpPost]
    [ActionName(nameof(Delete))]
    public async Task<IActionResult> DeleteConfirmed(Guid id, string? rowVersion, CancellationToken cancellationToken)
    {
        Result result = TryDecodeRowVersion(rowVersion, out var expectedRowVersion)
            ? await organizationService.DeleteAsync(id, expectedRowVersion, cancellationToken)
            : Result.Failure(OrganizationErrors.ConcurrencyConflict, OrganizationErrors.ConcurrencyConflictMessage);

        if (result.IsSuccess)
        {
            return Saved("Organization deleted.", Url.Action(nameof(Index))!);
        }

        // Re-render the confirmation with the current values and row version.
        var current = await organizationService.GetByIdAsync(id, cancellationToken);
        if (current.IsFailure)
        {
            return NotFound();
        }

        ModelState.AddModelError(string.Empty, result.ErrorMessage!);
        return FormView(nameof(Delete), current.Value!, StatusCodes.Status409Conflict);
    }

    private static int StatusFor(string errorCode) => errorCode == OrganizationErrors.Validation
        ? StatusCodes.Status422UnprocessableEntity
        : StatusCodes.Status409Conflict;

    /// <summary>Shows the error next to the field it is about, or in the form summary.</summary>
    private void AddError(string errorCode, string errorMessage)
    {
        var key = errorCode switch
        {
            OrganizationErrors.DuplicateCode => nameof(OrganizationFormViewModel.Code),
            OrganizationErrors.DuplicateName => nameof(OrganizationFormViewModel.Name),
            _ => string.Empty,
        };

        ModelState.AddModelError(key, errorMessage);
    }
}
