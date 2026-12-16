using SecurityLevelEntity = AccessControl.Domain.Entities.SecurityLevel;

namespace AccessControl.Application.Features.SecurityLevels;

public static class SecurityLevelErrors
{
    public const string NotFound = "SecurityLevel.NotFound";
    public const string Validation = SecurityLevelEntity.ValidationErrorCode;
    public const string DuplicateCode = "SecurityLevel.DuplicateCode";
    public const string DuplicateName = "SecurityLevel.DuplicateName";
    public const string InUse = "SecurityLevel.InUse";
    public const string ConcurrencyConflict = "SecurityLevel.ConcurrencyConflict";

    public const string NotFoundMessage = "The security level was not found.";
    public const string DuplicateCodeMessage = "Another security level already uses this code.";
    public const string DuplicateNameMessage = "Another security level already uses this name.";
    public const string InUseMessage = "Areas or rooms still use this security level. Give them another level first.";
    public const string ConcurrencyConflictMessage =
        "The security levels were changed by someone else after you opened them. Reload and try again.";
}
