using System.ComponentModel.DataAnnotations;
using AccessControl.Domain.Common;
using AccessControl.Domain.Entities;

namespace AccessControl.Web.Features.SecurityLevels.Models;

/// <summary>Create and edit share this form. The order is changed on the list, not here.</summary>
public sealed class SecurityLevelFormViewModel
{
    [Required]
    [StringLength(CodedText.CodeMaxLength)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [StringLength(CodedText.NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    [Range(1, SecurityLevel.MaxReviewMonths)]
    [Display(Name = "Review access every (months)")]
    public int? ReviewMonths { get; set; }

    [Display(Name = "The owner must approve access and visits")]
    public bool OwnerMustApprove { get; set; }

    [StringLength(CodedText.DescriptionMaxLength)]
    [DataType(DataType.MultilineText)]
    public string? Description { get; set; }

    /// <summary>Base64 row version captured when the edit form was loaded.</summary>
    public string? RowVersion { get; set; }
}
