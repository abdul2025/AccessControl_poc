using AccessControl.Domain.Enums.Locations;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.Locations.DTOs;

/// <summary>One location with its path, everything inside it and the controllers that belong to it.</summary>
/// <param name="CityId">The city of the site this location is in.</param>
/// <param name="Ancestors">From the site down to the direct parent; empty for a site.</param>
/// <param name="SecurityLevelName">The level that applies, its own or its area's; <c>null</c> for sites and buildings.</param>
/// <param name="Inside">Every location below this one, depth first.</param>
/// <param name="AllowedInside">What can be added directly inside.</param>
/// <param name="Scps">A site: all its controllers. Other locations: the controllers installed there.</param>
/// <param name="Boards">External boards installed in this location.</param>
/// <param name="AccessPoints">Access points that lead into this location or out of it to another one.</param>
public sealed record LocationDto(
    Guid Id,
    LocationLevel Level,
    string Code,
    string Name,
    Guid? CityId,
    string? CityName,
    string? Description,
    Guid OrganizationId,
    string OrganizationCode,
    string OrganizationName,
    IReadOnlyList<LocationRefDto> Ancestors,
    Guid? SecurityLevelId,
    string? SecurityLevelName,
    IReadOnlyList<LocationTreeItemDto> Inside,
    IReadOnlyList<LocationLevel> AllowedInside,
    IReadOnlyList<LocationScpItemDto> Scps,
    IReadOnlyList<LocationBoardItemDto> Boards,
    IReadOnlyList<LocationAccessPointItemDto> AccessPoints,
    DateTimeOffset CreatedAtUtc,
    string? CreatedBy,
    DateTimeOffset? UpdatedAtUtc,
    string? UpdatedBy,
    byte[] RowVersion)
{
    public LocationRefDto? Parent => Ancestors.Count > 0 ? Ancestors[^1] : null;

    /// <summary>Codes from the site down to this location, e.g. "HQ / A / GF".</summary>
    public string Path => string.Join(" / ", Ancestors.Select(ancestor => ancestor.Code).Append(Code));

    /// <summary>The level comes from the area this room is in.</summary>
    public bool InheritsSecurityLevel => SecurityLevelId is null && SecurityLevelName is not null;
}

public sealed record LocationRefDto(Guid Id, LocationLevel Level, string Code, string Name);

/// <param name="Depth">0 = directly inside the location that is shown.</param>
public sealed record LocationTreeItemDto(
    Guid Id,
    int Depth,
    LocationLevel Level,
    string Code,
    string Name,
    string? SecurityLevelName,
    bool InheritsSecurityLevel,
    IReadOnlyList<LocationLevel> AllowedInside);

public sealed record LocationBoardItemDto(Guid ScpId, string ScpName, short Number, SioModel Model, string Name);

/// <param name="LeadsHere">The access point leads into the location shown; otherwise it starts there.</param>
/// <param name="OtherSide">The location on the other side; <c>null</c> = outside.</param>
public sealed record LocationAccessPointItemDto(
    Guid ScpId,
    string ScpName,
    short Number,
    string Name,
    string Code,
    AccessPointPurpose Purpose,
    bool LeadsHere,
    string? OtherSide);

/// <summary>A controller listed on the page of its site or of the location it is installed in.</summary>
public sealed record LocationScpItemDto(Guid Id, string Name, short ScpNumber, ConnectionMode ConnectionMode, ScpSyncStatus SyncStatus);
