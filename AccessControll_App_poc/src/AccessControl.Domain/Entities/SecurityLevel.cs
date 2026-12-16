using AccessControl.Domain.Common;
using AccessControl.Domain.Common.Entities;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Domain.Entities;

/// <summary>
/// How sensitive an area or room is. The levels are data, because the final SMS values are not known yet (spec §3.8
/// rule 3). A security level describes a location; who may enter and when is an access level, a different thing.
/// </summary>
public sealed class SecurityLevel : AuditableEntity, IHasDisplayName
{
    public const string ValidationErrorCode = "SecurityLevel.Validation";
    public const int MaxReviewMonths = 120;

    private SecurityLevel()
    {
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;

    /// <summary>Order from lowest (1) to highest; changed only by moving the level up or down the list.</summary>
    public int Rank { get; private set; }

    /// <summary>How often the owner reviews access, in months; empty = not set yet.</summary>
    public int? ReviewMonths { get; private set; }

    /// <summary>Access requests and visits need the owner's approval, once those features exist.</summary>
    public bool OwnerMustApprove { get; private set; }

    public string? Description { get; private set; }

    public string DisplayName => Name;

    public static Result<SecurityLevel> Create(
        string code,
        string name,
        int rank,
        int? reviewMonths,
        bool ownerMustApprove,
        string? description)
    {
        var level = new SecurityLevel { Rank = rank };
        var result = level.Update(code, name, reviewMonths, ownerMustApprove, description);

        return result.IsSuccess
            ? Result<SecurityLevel>.Success(level)
            : Result<SecurityLevel>.Failure(result.ErrorCode!, result.ErrorMessage!);
    }

    public Result Update(string code, string name, int? reviewMonths, bool ownerMustApprove, string? description)
    {
        var normalizedCode = CodedText.NormalizeCode(code);
        var trimmedName = CodedText.NormalizeName(name);
        var trimmedDescription = CodedText.NormalizeOptional(description);

        if (CodedText.FindError(normalizedCode, trimmedName, trimmedDescription) is { } error)
        {
            return Result.Failure(ValidationErrorCode, error);
        }

        if (reviewMonths is < 1 or > MaxReviewMonths)
        {
            return Result.Failure(ValidationErrorCode, $"Review period must be between 1 and {MaxReviewMonths} months, or empty.");
        }

        Code = normalizedCode;
        Name = trimmedName;
        ReviewMonths = reviewMonths;
        OwnerMustApprove = ownerMustApprove;
        Description = trimmedDescription;

        return Result.Success();
    }

    public void SetRank(int rank) => Rank = rank;
}
