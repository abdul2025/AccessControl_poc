using System.ComponentModel.DataAnnotations;
using AccessControl.Domain.Common;

namespace AccessControl.Web.Features.Cities.Models;

/// <summary>Create and edit share this form.</summary>
public sealed class CityFormViewModel
{
    [Required]
    [StringLength(CodedText.CodeMaxLength)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [StringLength(CodedText.NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Base64 row version captured when the edit form was loaded.</summary>
    public string? RowVersion { get; set; }
}
