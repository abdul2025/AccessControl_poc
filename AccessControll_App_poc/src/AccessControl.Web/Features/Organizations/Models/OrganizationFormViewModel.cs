using System.ComponentModel.DataAnnotations;
using AccessControl.Domain.Common;

namespace AccessControl.Web.Features.Organizations.Models;

/// <summary>Create and edit share this form.</summary>
public sealed class OrganizationFormViewModel
{
    [Required]
    [StringLength(CodedText.CodeMaxLength)]
    [RegularExpression(CodedText.NoHyphenPattern, ErrorMessage = CodedText.NoHyphenMessage)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [StringLength(CodedText.NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    [StringLength(CodedText.DescriptionMaxLength)]
    [DataType(DataType.MultilineText)]
    public string? Description { get; set; }

    /// <summary>Base64 row version captured when the edit form was loaded.</summary>
    public string? RowVersion { get; set; }
}
