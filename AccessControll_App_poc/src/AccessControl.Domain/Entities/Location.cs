using AccessControl.Domain.Common;
using AccessControl.Domain.Common.Entities;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Enums.Locations;

namespace AccessControl.Domain.Entities;

/// <summary>
/// A location: site, building, area or room. All levels share one table, so an access point or
/// reader group needs a single link to "a location" (spec §3.8 rule 2). Locations exist only here; a controller never receives
/// one. Level and parent are fixed at creation.
/// </summary>
public sealed class Location : AuditableEntity, IHasDisplayName
{
    public const string ValidationErrorCode = "Location.Validation";
    public const string LevelNotAllowedErrorCode = "Location.LevelNotAllowed";
    public const string SecurityLevelErrorCode = "Location.SecurityLevel";
    public const string CityErrorCode = "Location.City";

    private Location()
    {
    }

    public LocationLevel Level { get; private set; }

    /// <summary>Set for a site only; every other location belongs to its site's organization.</summary>
    public Guid? OrganizationId { get; private set; }

    /// <summary>The location this one is directly inside; empty for a site.</summary>
    public Guid? ParentId { get; private set; }

    /// <summary>The site this location is in, kept on the row so a whole site is one query; empty for the site itself.</summary>
    public Guid? SiteId { get; private set; }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;

    /// <summary>
    /// Sites only: chosen from the shared list, used to group and filter, not a level of the tree. Required on every save;
    /// empty only on sites older than the list.
    /// </summary>
    public Guid? CityId { get; private set; }

    /// <summary>Areas and rooms only. Empty on a room means "same as its area" (see <see cref="CanInheritSecurityLevel"/>).</summary>
    public Guid? SecurityLevelId { get; private set; }

    public string? Description { get; private set; }

    public string DisplayName => Code;

    public static Result<Location> CreateSite(Guid organizationId, Guid cityId, string code, string name, string? description)
    {
        var site = new Location { Level = LocationLevel.Site };
        return ToResult(site, site.UpdateSite(organizationId, cityId, code, name, description));
    }

    /// <param name="parentIsSubArea">The parent is an area that is itself inside an area, so it cannot hold another one.</param>
    public static Result<Location> CreateInside(
        Location parent,
        bool parentIsSubArea,
        LocationLevel level,
        string code,
        string name,
        Guid? securityLevelId,
        string? description)
    {
        if (!AllowedInside(parent.Level, parentIsSubArea).Contains(level))
        {
            return Result<Location>.Failure(LevelNotAllowedErrorCode, "This kind of location cannot be added here.");
        }

        var location = new Location
        {
            Level = level,
            ParentId = parent.Id,
            SiteId = parent.SiteId ?? parent.Id,
        };

        return ToResult(location, location.UpdateInside(parent.Level, code, name, securityLevelId, description));
    }

    /// <summary>What can be added directly inside a location. Levels can be skipped, never reordered; areas nest one level deep.</summary>
    public static IReadOnlyList<LocationLevel> AllowedInside(LocationLevel parent, bool parentIsSubArea) => parent switch
    {
        LocationLevel.Site => [LocationLevel.Building, LocationLevel.Area],
        LocationLevel.Building => [LocationLevel.Area, LocationLevel.Room],
        LocationLevel.Area => parentIsSubArea ? [LocationLevel.Room] : [LocationLevel.Area, LocationLevel.Room],
        _ => [],
    };

    public static bool HasSecurityLevel(LocationLevel level) => level is LocationLevel.Area or LocationLevel.Room;

    /// <summary>Only a room inside an area can leave its level empty: it then follows the area. Nothing else has a default.</summary>
    public static bool CanInheritSecurityLevel(LocationLevel level, LocationLevel? parentLevel) =>
        level == LocationLevel.Room && parentLevel == LocationLevel.Area;

    public Result UpdateSite(Guid organizationId, Guid cityId, string code, string name, string? description)
    {
        if (Level != LocationLevel.Site)
        {
            return Invalid("Only a site has an organization and a city.");
        }

        if (organizationId == Guid.Empty)
        {
            return Invalid("Organization is required.");
        }

        if (cityId == Guid.Empty)
        {
            return Result.Failure(CityErrorCode, "Choose a city.");
        }

        var applied = ApplyText(code, name, description);
        if (applied.IsFailure)
        {
            return applied;
        }

        OrganizationId = organizationId;
        CityId = cityId;

        return Result.Success();
    }

    public Result UpdateInside(LocationLevel parentLevel, string code, string name, Guid? securityLevelId, string? description)
    {
        if (Level == LocationLevel.Site)
        {
            return Invalid("A site is not inside another location.");
        }

        if (!HasSecurityLevel(Level) && securityLevelId is not null)
        {
            return Result.Failure(SecurityLevelErrorCode, "Only areas and rooms have a security level.");
        }

        if (HasSecurityLevel(Level) && securityLevelId is null && !CanInheritSecurityLevel(Level, parentLevel))
        {
            return Result.Failure(SecurityLevelErrorCode, "Choose a security level.");
        }

        var applied = ApplyText(code, name, description);
        if (applied.IsFailure)
        {
            return applied;
        }

        SecurityLevelId = securityLevelId;

        return Result.Success();
    }

    private Result ApplyText(string code, string name, string? description)
    {
        var normalizedCode = CodedText.NormalizeCode(code);
        var trimmedName = CodedText.NormalizeName(name);
        var trimmedDescription = CodedText.NormalizeOptional(description);

        if ((CodedText.FindError(normalizedCode, trimmedName, trimmedDescription) ?? CodedText.FindHyphenError(normalizedCode)) is { } error)
        {
            return Invalid(error);
        }

        Code = normalizedCode;
        Name = trimmedName;
        Description = trimmedDescription;

        return Result.Success();
    }

    private static Result<Location> ToResult(Location location, Result result) => result.IsSuccess
        ? Result<Location>.Success(location)
        : Result<Location>.Failure(result.ErrorCode!, result.ErrorMessage!);

    private static Result Invalid(string message) => Result.Failure(ValidationErrorCode, message);
}
