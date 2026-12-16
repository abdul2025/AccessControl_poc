using CityEntity = AccessControl.Domain.Entities.City;

namespace AccessControl.Application.Features.Cities;

public static class CityErrors
{
    public const string NotFound = "City.NotFound";
    public const string Validation = CityEntity.ValidationErrorCode;
    public const string DuplicateCode = "City.DuplicateCode";
    public const string DuplicateName = "City.DuplicateName";
    public const string HasSites = "City.HasSites";
    public const string ConcurrencyConflict = "City.ConcurrencyConflict";

    public const string NotFoundMessage = "The city was not found.";
    public const string DuplicateCodeMessage = "Another city already uses this code.";
    public const string DuplicateNameMessage = "Another city already uses this name.";
    public const string HasSitesMessage = "This city still has sites. Give them another city first.";
    public const string ConcurrencyConflictMessage =
        "This city was changed by someone else after you opened it. Reload and try again.";
}
