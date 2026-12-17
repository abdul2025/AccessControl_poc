using System.ComponentModel.DataAnnotations;
using System.Globalization;
using AccessControl.Application.Common.Paging;
using AccessControl.Application.Features.PendingScps.DTOs;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using ScpEntity = AccessControl.Domain.Entities.Scp;

namespace AccessControl.Web.Features.Scps.Models;

/// <summary>
/// Create and edit share this form. Model, time zone and PIN length are set only on create (allocation is fixed at creation,
/// spec §3.7 rule 4a). Display-only values are [BindNever] and reloaded by the controller on every render.
/// </summary>
public sealed class ScpFormViewModel : IValidatableObject
{
    public const double DefaultUtcOffsetHours = 3;   // Saudi Arabia, UTC+03:00 (spec §6.2)

    [Required]
    [Display(Name = "Site")]
    public Guid? SiteId { get; set; }

    [Display(Name = "Installed in")]
    public Guid? InstalledInId { get; set; }

    [Required]
    [StringLength(ScpEntity.NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [Range(ScpEntity.MinScpNumber, ScpEntity.MaxScpNumber)]
    [Display(Name = "Controller number (SCP ID)")]
    public short? ScpNumber { get; set; }

    [Display(Name = "Model")]
    public ScpModel? Model { get; set; } = ScpModel.X1100;

    [Required]
    [Display(Name = "Connection mode")]
    public ConnectionMode? ConnectionMode { get; set; } = Domain.Enums.Scps.ConnectionMode.IpClient;

    [Range(1, int.MaxValue)]
    [Display(Name = "Serial number")]
    public int? SerialNumber { get; set; }

    [StringLength(ScpEntity.HostMaxLength)]
    [Display(Name = "IP address or host name")]
    public string? IpAddress { get; set; }

    [Range(1, 65535)]
    public int? Port { get; set; }

    [StringLength(ScpEntity.DescriptionMaxLength)]
    [DataType(DataType.MultilineText)]
    public string? Description { get; set; }

    [Range(-12, 14)]
    [Display(Name = "Time zone (UTC offset, hours)")]
    public double? UtcOffsetHours { get; set; } = DefaultUtcOffsetHours;

    [Required(ErrorMessage = "PIN length is required.")]
    [Range(ScpAllocation.MinPinDigits, ScpAllocation.MaxPinDigits, ErrorMessage = "PIN length must be between {1} and {2} digits.")]
    [Display(Name = "PIN length (maximum digits)")]
    public short? PinDigits { get; set; } = ScpAllocation.DefaultPinDigits;

    /// <summary>Base64 row version captured when the edit form was loaded.</summary>
    public string? RowVersion { get; set; }

    [BindNever]
    public IReadOnlyList<SiteOptionDto> SiteOptions { get; set; } = [];

    /// <summary>Buildings, areas and rooms of every site; the form shows those of the selected site.</summary>
    [BindNever]
    public IReadOnlyList<InstalledInOptionDto> InstalledInOptions { get; set; } = [];

    [BindNever]
    public bool IsEdit { get; set; }

    [BindNever]
    public bool CanChangeScpNumber { get; set; } = true;

    /// <summary>
    /// Create only, always set: the available controller the record is for. Posted back (hidden); the service takes
    /// serial, connection mode, address and model from that controller, so they are never posted.
    /// </summary>
    public Guid? PendingScpId { get; set; }

    /// <summary>The available controller this form creates a record for, shown read-only at the top.</summary>
    [BindNever]
    [ValidateNever]
    public PendingScpDto? FromController { get; set; }

    /// <summary>Edit only: serial and connection mode are fixed (spec §3.7 rule 4).</summary>
    [BindNever]
    public bool IsIdentityLocked { get; set; }

    /// <summary>Serial, connection mode (and model on create) are shown read-only.</summary>
    public bool IsIdentityFixed => PendingScpId is not null || IsIdentityLocked;

    /// <summary>Edit only: the allocation fixed at creation, shown read-only.</summary>
    [BindNever]
    public ScpAllocationDto? Allocation { get; set; }

    public IEnumerable<SelectListItem> SiteItems() =>
        SiteOptions.Select(site => new SelectListItem(site.DisplayName, site.Id.ToString()));

    /// <summary>Quick field-level feedback for the mode-dependent fields; the domain enforces the same rules.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PendingScpId is null && ConnectionMode == Domain.Enums.Scps.ConnectionMode.IpServer && string.IsNullOrWhiteSpace(IpAddress))
        {
            yield return new ValidationResult("IP address or host name is required for an IP Server controller.", [nameof(IpAddress)]);
        }
    }
}

/// <summary>Adding a controller, step 1: the available controllers one can be created from.</summary>
public sealed record ScpSelectViewModel(IReadOnlyList<PendingScpDto> Controllers, Guid? SiteId);

public sealed record ScpDetailsViewModel(ScpDto Scp, string RowVersion)
{
    public Guid Id => Scp.Id;

    public string DisplayName => $"SCP {Scp.ScpNumber} — {Scp.Name}";

    public static ScpDetailsViewModel From(ScpDto dto) => new(dto, Convert.ToBase64String(dto.RowVersion));
}

/// <summary>The list page; RouteValues keeps the current filters on pager links.</summary>
public sealed record ScpListViewModel(
    PagedResponse<ScpListItemDto> Page,
    ScpListFilter Filter,
    IReadOnlyList<SiteOptionDto> SiteOptions)
{
    public Dictionary<string, string> RouteValues(int? page = null)
    {
        var values = new Dictionary<string, string>();
        if (Filter.Search is { } search)
        {
            values["search"] = search;
        }

        if (Filter.SiteId is { } siteId)
        {
            values["siteId"] = siteId.ToString();
        }

        if (page is > 1)
        {
            values["page"] = page.Value.ToString(CultureInfo.InvariantCulture);
        }

        return values;
    }
}
