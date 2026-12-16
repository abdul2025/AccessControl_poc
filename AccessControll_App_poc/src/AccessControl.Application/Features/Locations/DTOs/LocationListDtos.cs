using AccessControl.Domain.Enums.Locations;

namespace AccessControl.Application.Features.Locations.DTOs;

/// <param name="Path">Codes from the site down to this location, e.g. "HQ / A / GF".</param>
/// <param name="CityName">The city of the location's site.</param>
/// <param name="LocationCount">Sites only: every location inside.</param>
/// <param name="Inside">Sites only: the same locations as a tree, depth first.</param>
/// <param name="ScpCount">A site: its controllers. Other locations: controllers installed there.</param>
public sealed record LocationListItemDto(
    Guid Id,
    LocationLevel Level,
    string Path,
    string Name,
    string? CityName,
    string OrganizationCode,
    int LocationCount,
    IReadOnlyList<LocationTreeItemDto> Inside,
    int ScpCount);

/// <summary>
/// Optional list filters; untrusted query-string input is normalized here, once. Without a search only sites are
/// listed; a search looks at every level.
/// </summary>
public sealed record LocationListFilter
{
    public const int MaxSearchLength = 100;

    public LocationListFilter(string? search = null, Guid? organizationId = null, Guid? cityId = null)
    {
        var trimmed = search?.Trim();
        Search = string.IsNullOrEmpty(trimmed)
            ? null
            : trimmed.Length > MaxSearchLength ? trimmed[..MaxSearchLength] : trimmed;
        OrganizationId = organizationId == Guid.Empty ? null : organizationId;
        CityId = cityId == Guid.Empty ? null : cityId;
    }

    public string? Search { get; }

    public Guid? OrganizationId { get; }

    public Guid? CityId { get; }

    public bool IsEmpty => Search is null && OrganizationId is null && CityId is null;
}
