using OrganizationEntity = AccessControl.Domain.Entities.Organization;

namespace AccessControl.Application.Features.Organizations;

public static class OrganizationErrors
{
    public const string NotFound = "Organization.NotFound";
    public const string Validation = OrganizationEntity.ValidationErrorCode;
    public const string DuplicateCode = "Organization.DuplicateCode";
    public const string DuplicateName = "Organization.DuplicateName";
    public const string HasSites = "Organization.HasSites";
    public const string ConcurrencyConflict = "Organization.ConcurrencyConflict";

    public const string NotFoundMessage = "The organization was not found.";
    public const string DuplicateCodeMessage = "Another organization already uses this code.";
    public const string DuplicateNameMessage = "Another organization already uses this name.";
    public const string HasSitesMessage = "This organization still has sites. Delete them or move them to another organization first.";
    public const string ConcurrencyConflictMessage =
        "This organization was changed by someone else after you opened it. Reload and try again.";
}
