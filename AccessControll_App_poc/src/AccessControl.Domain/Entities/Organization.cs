using AccessControl.Domain.Common;
using AccessControl.Domain.Common.Entities;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Domain.Entities;

/// <summary>
/// A company that owns sites (SANS, SACA, NERA): the top of the location structure (spec §3.8). Its internal structure —
/// sectors, directorates, departments, units — describes people, not locations, and is not modelled here.
/// </summary>
public sealed class Organization : AuditableEntity, IHasDisplayName
{
    public const string ValidationErrorCode = "Organization.Validation";

    private Organization()
    {
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }

    public string DisplayName => Code;

    public static Result<Organization> Create(string code, string name, string? description)
    {
        var organization = new Organization();
        var result = organization.Update(code, name, description);

        return result.IsSuccess
            ? Result<Organization>.Success(organization)
            : Result<Organization>.Failure(result.ErrorCode!, result.ErrorMessage!);
    }

    public Result Update(string code, string name, string? description)
    {
        var normalizedCode = CodedText.NormalizeCode(code);
        var trimmedName = CodedText.NormalizeName(name);
        var trimmedDescription = CodedText.NormalizeOptional(description);

        if ((CodedText.FindError(normalizedCode, trimmedName, trimmedDescription) ?? CodedText.FindHyphenError(normalizedCode)) is { } error)
        {
            return Result.Failure(ValidationErrorCode, error);
        }

        Code = normalizedCode;
        Name = trimmedName;
        Description = trimmedDescription;

        return Result.Success();
    }
}
