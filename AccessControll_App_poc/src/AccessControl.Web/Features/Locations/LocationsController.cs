using AccessControl.Application.Common.Paging;
using AccessControl.Application.Features.Cities.Interfaces;
using AccessControl.Application.Features.Locations;
using AccessControl.Application.Features.Locations.DTOs;
using AccessControl.Application.Features.Locations.Interfaces;
using AccessControl.Application.Features.Organizations.Interfaces;
using AccessControl.Application.Features.SecurityLevels.Interfaces;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Enums.Locations;
using AccessControl.Web.Authorization;
using AccessControl.Web.Controllers;
using AccessControl.Web.Features.Locations.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LocationEntity = AccessControl.Domain.Entities.Location;

namespace AccessControl.Web.Features.Locations;

/// <summary>Locations: sites, buildings, areas and rooms. They exist only in the database; no controller receives them.</summary>
[Authorize(Policy = AuthorizationPolicies.LocationConfiguration)]
public sealed class LocationsController(
    ILocationService locationService,
    IOrganizationService organizationService,
    ICityService cityService,
    ISecurityLevelService securityLevelService) : ModalFormController
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        Guid? organizationId = null,
        Guid? cityId = null,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        var filter = new LocationListFilter(search, organizationId, cityId);
        var list = await locationService.ListAsync(filter, new PagedRequest(page), cancellationToken);
        var organizations = await organizationService.ListAsync(cancellationToken);

        var cities = await cityService.ListAsync(cancellationToken);

        return View(new LocationListViewModel(list.Value!, filter, organizations.Value!, cities.Value!));
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var result = await locationService.GetByIdAsync(id, cancellationToken);
        return result.IsSuccess ? View(LocationDetailsViewModel.From(result.Value!)) : NotFound();
    }

    [HttpGet]
    public async Task<IActionResult> Create(
        LocationLevel level = LocationLevel.Site,
        Guid? parentId = null,
        Guid? organizationId = null,
        Guid? cityId = null,
        CancellationToken cancellationToken = default)
    {
        var form = new LocationFormViewModel { Level = level, ParentId = parentId, OrganizationId = organizationId, CityId = cityId };
        return await CreateViewAsync(form, StatusCodes.Status200OK, cancellationToken);
    }

    [HttpPost]
    public async Task<IActionResult> Create(LocationFormViewModel form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await CreateViewAsync(form, StatusCodes.Status422UnprocessableEntity, cancellationToken);
        }

        var result = form.IsSite
            ? await locationService.CreateSiteAsync(
                new CreateSiteDto(
                    form.OrganizationId ?? Guid.Empty, form.CityId ?? Guid.Empty, form.Code, form.Name, form.Description),
                cancellationToken)
            : await locationService.CreateInsideAsync(
                new CreateLocationInsideDto(
                    form.ParentId ?? Guid.Empty, form.Level, form.Code, form.Name, form.SecurityLevelId, form.Description),
                cancellationToken);

        if (result.IsFailure)
        {
            AddError(result.ErrorCode!, result.ErrorMessage!);
            return await CreateViewAsync(form, StatusFor(result.ErrorCode!), cancellationToken);
        }

        return Saved(
            $"{LocationLabels.ToLabel(form.Level)} created.",
            ModalReturnUrl ?? Url.Action(nameof(Details), new { id = result.Value })!);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var result = await locationService.GetByIdAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            return NotFound();
        }

        var location = result.Value!;
        var form = new LocationFormViewModel
        {
            OrganizationId = location.OrganizationId,
            Code = location.Code,
            Name = location.Name,
            CityId = location.CityId,
            SecurityLevelId = location.SecurityLevelId,
            Description = location.Description,
            RowVersion = Convert.ToBase64String(location.RowVersion),
        };

        return await EditViewAsync(location, form, StatusCodes.Status200OK, cancellationToken);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, LocationFormViewModel form, CancellationToken cancellationToken)
    {
        if (!TryDecodeRowVersion(form.RowVersion, out var rowVersion))
        {
            ModelState.AddModelError(string.Empty, LocationErrors.ConcurrencyConflictMessage);
        }

        var result = ModelState.IsValid
            ? await locationService.UpdateAsync(
                id,
                new UpdateLocationDto(
                    form.OrganizationId, form.CityId, form.Code, form.Name, form.SecurityLevelId, form.Description, rowVersion),
                cancellationToken)
            : null;

        if (result is { IsSuccess: true })
        {
            return Saved("Location updated.", ModalReturnUrl ?? Url.Action(nameof(Details), new { id })!);
        }

        var current = await locationService.GetByIdAsync(id, cancellationToken);
        if (current.IsFailure)
        {
            return NotFound();
        }

        if (result is not null)
        {
            AddError(result.ErrorCode!, result.ErrorMessage!);
        }

        return await EditViewAsync(
            current.Value!,
            form,
            result is null ? StatusCodes.Status422UnprocessableEntity : StatusFor(result.ErrorCode!),
            cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await locationService.GetByIdAsync(id, cancellationToken);
        return result.IsSuccess ? FormView(nameof(Delete), LocationDetailsViewModel.From(result.Value!)) : NotFound();
    }

    [HttpPost]
    [ActionName(nameof(Delete))]
    public async Task<IActionResult> DeleteConfirmed(Guid id, string? rowVersion, CancellationToken cancellationToken)
    {
        // Read first: after the delete the parent page to return to can no longer be found.
        var current = await locationService.GetByIdAsync(id, cancellationToken);
        if (current.IsFailure)
        {
            return NotFound();
        }

        Result result = TryDecodeRowVersion(rowVersion, out var expectedRowVersion)
            ? await locationService.DeleteAsync(id, expectedRowVersion, cancellationToken)
            : Result.Failure(LocationErrors.ConcurrencyConflict, LocationErrors.ConcurrencyConflictMessage);

        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            return FormView(nameof(Delete), LocationDetailsViewModel.From(current.Value!), StatusCodes.Status409Conflict);
        }

        var parent = current.Value!.Parent;
        return Saved(
            $"{LocationLabels.ToLabel(current.Value.Level)} deleted.",
            parent is null ? Url.Action(nameof(Index))! : Url.Action(nameof(Details), new { id = parent.Id })!);
    }

    private async Task<IActionResult> CreateViewAsync(LocationFormViewModel form, int statusCode, CancellationToken cancellationToken)
    {
        if (!form.IsSite)
        {
            // Level and parent come from the link that opened the form; anything else is not a valid address.
            var parent = await locationService.GetByIdAsync(form.ParentId ?? Guid.Empty, cancellationToken);
            if (parent.IsFailure || !parent.Value!.AllowedInside.Contains(form.Level))
            {
                return NotFound();
            }

            form.ParentPath = parent.Value.Path;
            SetAreaSecurityLevel(form, parent.Value.Level, parent.Value.SecurityLevelName);
        }

        await LoadOptionsAsync(form, cancellationToken);
        return FormView(nameof(Create), form, statusCode);
    }

    private async Task<IActionResult> EditViewAsync(
        LocationDto location,
        LocationFormViewModel form,
        int statusCode,
        CancellationToken cancellationToken)
    {
        form.Level = location.Level;
        if (location.Parent is { } parent)
        {
            form.ParentPath = string.Join(" / ", location.Ancestors.Select(ancestor => ancestor.Code));
            if (LocationEntity.CanInheritSecurityLevel(location.Level, parent.Level))
            {
                var area = await locationService.GetByIdAsync(parent.Id, cancellationToken);
                SetAreaSecurityLevel(form, parent.Level, area.Value?.SecurityLevelName);
            }
        }

        await LoadOptionsAsync(form, cancellationToken);
        return FormView(nameof(Edit), form, statusCode);
    }

    private static void SetAreaSecurityLevel(LocationFormViewModel form, LocationLevel parentLevel, string? parentSecurityLevel) =>
        form.AreaSecurityLevel = LocationEntity.CanInheritSecurityLevel(form.Level, parentLevel) ? parentSecurityLevel : null;

    private async Task LoadOptionsAsync(LocationFormViewModel form, CancellationToken cancellationToken)
    {
        if (form.IsSite)
        {
            form.Organizations = (await organizationService.ListAsync(cancellationToken)).Value!;
            form.Cities = (await cityService.ListAsync(cancellationToken)).Value!;
        }

        if (form.HasSecurityLevel)
        {
            form.SecurityLevels = (await securityLevelService.ListAsync(cancellationToken)).Value!;
        }
    }

    private static int StatusFor(string errorCode) => errorCode switch
    {
        LocationErrors.ConcurrencyConflict or LocationErrors.DuplicateCode or LocationErrors.DuplicateName
            or LocationErrors.CodeIsAccessPointNumber or LocationErrors.ParentNotFound => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status422UnprocessableEntity,
    };

    /// <summary>Shows the error next to the field it is about, or in the form summary.</summary>
    private void AddError(string errorCode, string errorMessage)
    {
        var key = errorCode switch
        {
            LocationErrors.DuplicateCode or LocationErrors.CodeIsAccessPointNumber => nameof(LocationFormViewModel.Code),
            LocationErrors.DuplicateName => nameof(LocationFormViewModel.Name),
            LocationErrors.SecurityLevel => nameof(LocationFormViewModel.SecurityLevelId),
            LocationErrors.City => nameof(LocationFormViewModel.CityId),
            LocationErrors.OrganizationNotFound => nameof(LocationFormViewModel.OrganizationId),
            _ => string.Empty,
        };

        ModelState.AddModelError(key, errorMessage);
    }
}
