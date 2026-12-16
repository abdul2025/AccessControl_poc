using AccessControl.Domain.Enums.Locations;

namespace AccessControl.Application.Features.Locations.DTOs;

public sealed record CreateSiteDto(Guid OrganizationId, Guid CityId, string Code, string Name, string? Description);

public sealed record CreateLocationInsideDto(
    Guid ParentId,
    LocationLevel Level,
    string Code,
    string Name,
    Guid? SecurityLevelId,
    string? Description);

/// <summary>
/// Level and parent are not here: they are fixed at creation. Organization and city apply to sites, the security level
/// to areas and rooms.
/// </summary>
public sealed record UpdateLocationDto(
    Guid? OrganizationId,
    Guid? CityId,
    string Code,
    string Name,
    Guid? SecurityLevelId,
    string? Description,
    byte[] RowVersion);
