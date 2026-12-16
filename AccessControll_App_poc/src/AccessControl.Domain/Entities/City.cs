using AccessControl.Domain.Common;
using AccessControl.Domain.Common.Entities;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Domain.Entities;

/// <summary>
/// A city a site is in (spec §3.8 rule 1). One list shared by all organizations, not a level of the location tree:
/// nothing belongs to a city itself, it groups and filters sites.
/// </summary>
public sealed class City : AuditableEntity, IHasDisplayName
{
    public const string ValidationErrorCode = "City.Validation";

    private City()
    {
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;

    public string DisplayName => Code;

    public static Result<City> Create(string code, string name)
    {
        var city = new City();
        var result = city.Update(code, name);

        return result.IsSuccess
            ? Result<City>.Success(city)
            : Result<City>.Failure(result.ErrorCode!, result.ErrorMessage!);
    }

    public Result Update(string code, string name)
    {
        var normalizedCode = CodedText.NormalizeCode(code);
        var trimmedName = CodedText.NormalizeName(name);

        if (CodedText.FindError(normalizedCode, trimmedName, description: null) is { } error)
        {
            return Result.Failure(ValidationErrorCode, error);
        }

        Code = normalizedCode;
        Name = trimmedName;

        return Result.Success();
    }
}
