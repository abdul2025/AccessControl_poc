using System.ComponentModel.DataAnnotations;
using System.Globalization;
using AccessControl.Application.Common.Paging;
using AccessControl.Application.Features.Cities.DTOs;
using AccessControl.Application.Features.Locations.DTOs;
using AccessControl.Application.Features.Organizations.DTOs;
using AccessControl.Application.Features.SecurityLevels.DTOs;
using AccessControl.Domain.Common;
using AccessControl.Domain.Enums.Locations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using LocationEntity = AccessControl.Domain.Entities.Location;

namespace AccessControl.Web.Features.Locations.Models;

/// <summary>
/// One form for every level, create and edit; which fields it shows depends on the level. Level and parent are fixed at
/// creation. Display-only values are [BindNever] and reloaded by the controller on every render.
/// </summary>
public sealed class LocationFormViewModel
{
    public LocationLevel Level { get; set; } = LocationLevel.Site;

    /// <summary>The location to add this one to; empty for a site. Only read on create.</summary>
    public Guid? ParentId { get; set; }

    [Display(Name = "Organization")]
    public Guid? OrganizationId { get; set; }

    [Required]
    [StringLength(CodedText.CodeMaxLength)]
    [RegularExpression(CodedText.NoHyphenPattern, ErrorMessage = CodedText.NoHyphenMessage)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [StringLength(CodedText.NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "City")]
    public Guid? CityId { get; set; }

    [Display(Name = "Security level")]
    public Guid? SecurityLevelId { get; set; }

    [StringLength(CodedText.DescriptionMaxLength)]
    [DataType(DataType.MultilineText)]
    public string? Description { get; set; }

    /// <summary>Base64 row version captured when the edit form was loaded.</summary>
    public string? RowVersion { get; set; }

    [BindNever]
    [ValidateNever]
    public string? ParentPath { get; set; }

    /// <summary>The parent area's level when this room may follow it; otherwise empty and a level must be chosen.</summary>
    [BindNever]
    [ValidateNever]
    public string? AreaSecurityLevel { get; set; }

    [BindNever]
    [ValidateNever]
    public IReadOnlyList<OrganizationDto> Organizations { get; set; } = [];

    [BindNever]
    [ValidateNever]
    public IReadOnlyList<CityDto> Cities { get; set; } = [];

    [BindNever]
    [ValidateNever]
    public IReadOnlyList<SecurityLevelDto> SecurityLevels { get; set; } = [];

    public bool IsSite => Level == LocationLevel.Site;

    public bool HasSecurityLevel => LocationEntity.HasSecurityLevel(Level);

    public IEnumerable<SelectListItem> OrganizationItems() =>
        Organizations.Select(organization => new SelectListItem($"{organization.Code} — {organization.Name}", organization.Id.ToString()));

    public IEnumerable<SelectListItem> CityItems() =>
        Cities.Select(city => new SelectListItem(city.Name, city.Id.ToString()));

    public IEnumerable<SelectListItem> SecurityLevelItems() =>
        SecurityLevels.Select(level => new SelectListItem(level.Name, level.Id.ToString()));
}

public sealed record LocationDetailsViewModel(LocationDto Location, string RowVersion)
{
    public bool IsInUse => Location.Inside.Count > 0 || Location.Scps.Count > 0
        || Location.Boards.Count > 0 || Location.AccessPoints.Count > 0;

    public static LocationDetailsViewModel From(LocationDto dto) => new(dto, Convert.ToBase64String(dto.RowVersion));
}

/// <summary>The list page; RouteValues keeps the current filters on pager links.</summary>
public sealed record LocationListViewModel(
    PagedResponse<LocationListItemDto> Page,
    LocationListFilter Filter,
    IReadOnlyList<OrganizationDto> Organizations,
    IReadOnlyList<CityDto> Cities)
{
    public Dictionary<string, string> RouteValues(int? page = null)
    {
        var values = new Dictionary<string, string>();
        if (Filter.Search is { } search)
        {
            values["search"] = search;
        }

        if (Filter.OrganizationId is { } organizationId)
        {
            values["organizationId"] = organizationId.ToString();
        }

        if (Filter.CityId is { } cityId)
        {
            values["cityId"] = cityId.ToString();
        }

        if (page is > 1)
        {
            values["page"] = page.Value.ToString(CultureInfo.InvariantCulture);
        }

        return values;
    }
}
