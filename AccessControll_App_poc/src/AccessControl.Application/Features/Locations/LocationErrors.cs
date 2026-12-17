using LocationEntity = AccessControl.Domain.Entities.Location;

namespace AccessControl.Application.Features.Locations;

public static class LocationErrors
{
    public const string NotFound = "Location.NotFound";
    public const string Validation = LocationEntity.ValidationErrorCode;
    public const string LevelNotAllowed = LocationEntity.LevelNotAllowedErrorCode;
    public const string City = LocationEntity.CityErrorCode;
    public const string SecurityLevel = LocationEntity.SecurityLevelErrorCode;
    public const string ParentNotFound = "Location.ParentNotFound";
    public const string OrganizationNotFound = "Location.OrganizationNotFound";
    public const string DuplicateCode = "Location.DuplicateCode";
    public const string DuplicateName = "Location.DuplicateName";
    public const string CodeIsAccessPointNumber = "Location.CodeIsAccessPointNumber";
    public const string HasLocations = "Location.HasLocations";
    public const string HasScps = "Location.HasScps";
    public const string HasAccessPoints = "Location.HasAccessPoints";
    public const string ConcurrencyConflict = "Location.ConcurrencyConflict";

    public const string NotFoundMessage = "The location was not found.";
    public const string ParentNotFoundMessage = "The location this belongs to no longer exists.";
    public const string OrganizationNotFoundMessage = "The selected organization does not exist.";
    public const string CityNotFoundMessage = "The selected city does not exist.";
    public const string SecurityLevelNotFoundMessage = "The selected security level does not exist.";
    public const string DuplicateCodeMessage = "Another location directly inside the same parent already uses this code.";
    public const string DuplicateNameMessage = "Another location directly inside the same parent already uses this name.";
    public const string CodeIsAccessPointNumberMessage =
        "An access point into the location above already uses this number in its generated name. Choose another code.";
    public const string HasLocationsMessage = "There are still locations inside this one. Delete them first.";
    public const string HasScpsMessage = "Controllers or boards still use this location. Move or delete them first.";
    public const string HasAccessPointsMessage = "Access points still lead to or from this location. Change or remove them first.";
    public const string ConcurrencyConflictMessage =
        "This location was changed by someone else after you opened it. Reload and try again.";
}
