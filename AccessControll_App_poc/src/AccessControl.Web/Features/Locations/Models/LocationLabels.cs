using AccessControl.Domain.Enums.Locations;

namespace AccessControl.Web.Features.Locations.Models;

public static class LocationLabels
{
    public static string ToLabel(LocationLevel level) => level switch
    {
        LocationLevel.Site => "Site",
        LocationLevel.Building => "Building",
        LocationLevel.Area => "Area",
        LocationLevel.Room => "Room",
        _ => level.ToString(),
    };

    /// <summary>For use inside a sentence or after a verb: "Add building".</summary>
    public static string ToNoun(LocationLevel level) => ToLabel(level).ToLowerInvariant();

    public static string ToCodeHint(LocationLevel level) => level switch
    {
        LocationLevel.Site => "Unique in the organization, e.g. HQ.",
        LocationLevel.Building => "Unique in the site, e.g. A.",
        LocationLevel.Area => "A floor, wing, department or yard. Unique in its parent, e.g. GF.",
        _ => "Unique in its parent, e.g. SRV.",
    };
}
