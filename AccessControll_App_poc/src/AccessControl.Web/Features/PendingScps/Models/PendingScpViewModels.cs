using System.ComponentModel.DataAnnotations;
using AccessControl.Application.Features.PendingScps.DTOs;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace AccessControl.Web.Features.PendingScps.Models;

/// <summary>The Available controllers list, shown as a section of the Gateway driver page.</summary>
public sealed record PendingScpListViewModel(
    IReadOnlyList<PendingScpDto> Items,
    PendingScpView View,
    PendingScpCountsDto Counts,
    DateTimeOffset NowUtc);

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
