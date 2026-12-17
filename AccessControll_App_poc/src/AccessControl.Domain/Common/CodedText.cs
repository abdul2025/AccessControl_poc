namespace AccessControl.Domain.Common;

/// <summary>Code, name and description rules shared by organizations, locations and security levels.</summary>
public static class CodedText
{
    public const int CodeMaxLength = 20;
    public const int NameMaxLength = 150;
    public const int DescriptionMaxLength = 2000;

    /// <summary>Codes of organizations and locations: a hyphen would make two generated access point names read the same.</summary>
    public const string NoHyphenPattern = "[^-]*";
    public const string NoHyphenMessage = "A code cannot contain a hyphen (-), because hyphens separate the codes in access point names.";

    /// <summary>Codes compare case-insensitively, so they are stored upper-case and trimmed.</summary>
    public static string NormalizeCode(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    public static string NormalizeName(string? name) => (name ?? string.Empty).Trim();

    public static string? NormalizeOptional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    internal static string? FindHyphenError(string code) => code.Contains('-') ? NoHyphenMessage : null;

    /// <summary>The first broken rule of already normalized values, or <c>null</c> when all are valid.</summary>
    internal static string? FindError(string code, string name, string? description)
    {
        if (code.Length is 0 or > CodeMaxLength)
        {
            return $"Code is required and must be at most {CodeMaxLength} characters.";
        }

        if (name.Length is 0 or > NameMaxLength)
        {
            return $"Name is required and must be at most {NameMaxLength} characters.";
        }

        return description is { Length: > DescriptionMaxLength }
            ? $"Description must be at most {DescriptionMaxLength} characters."
            : null;
    }
}
