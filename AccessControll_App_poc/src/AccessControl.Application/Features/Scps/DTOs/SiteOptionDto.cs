using AccessControl.Application.Features.Locations;

namespace AccessControl.Application.Features.Scps.DTOs;

/// <summary>A site a controller form can select. Site codes are unique only inside their organization.</summary>
public sealed record SiteOptionDto(Guid Id, string OrganizationCode, string? CityName, string Code, string Name)
{
    public string DisplayName => $"{SitePath.Format(OrganizationCode, CityName, Code)} — {Name}";
}

/// <summary>A building, area or room a controller can be installed in.</summary>
/// <param name="Label">Codes from the site down and the name, e.g. "HQ / A / COMMS — Comms room".</param>
public sealed record InstalledInOptionDto(Guid Id, Guid SiteId, string Label);
