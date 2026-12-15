using System.ComponentModel.DataAnnotations;
using AccessControl.Application.Features.PendingScps.DTOs;
using AccessControl.Domain.Entities;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace AccessControl.Web.Features.PendingScps.Models;

/// <summary>The Available controllers list, shown as a section of the Gateway driver page.</summary>
public sealed record PendingScpListViewModel(
    IReadOnlyList<PendingScpDto> Items,
    PendingScpView View,
    PendingScpCountsDto Counts,
    DateTimeOffset NowUtc);

/// <summary>Connect an IP Server controller by address: adds it to the available controllers, not to the controllers.</summary>
public sealed class ConnectFormViewModel
{
    [Required(ErrorMessage = "Enter the controller's IP address or host name.")]
    [StringLength(Scp.HostMaxLength)]
    [Display(Name = "IP address or host name")]
    public string? IpAddress { get; set; }

    [Required(ErrorMessage = "Enter the port.")]
    [Range(1, 65535)]
    public int? Port { get; set; } = Scp.DefaultPort;
}

public sealed class LinkFormViewModel
{
    // Display data loaded by the controller, never posted: excluded from binding and from the implicit "required"
    // validation MVC applies to non-nullable reference properties.
    [BindNever]
    [ValidateNever]
    public PendingScpDto Pending { get; set; } = null!;

    [BindNever]
    [ValidateNever]
    public IReadOnlyList<LinkCandidateDto> Candidates { get; set; } = [];

    [Required(ErrorMessage = "Choose the controller record to link.")]
    [Display(Name = "Controller record")]
    public Guid? ScpId { get; set; }
}
