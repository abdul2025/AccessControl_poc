using System.ComponentModel.DataAnnotations;
using AccessControl.Application.Features.ControllerCommands.DTOs;
using AccessControl.Domain.Entities;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AccessControl.Web.Features.CardReads.Models;

/// <summary>
/// "Simulate a card read" (docs/plans/simulate-card-read.md): the controller handles the card at the chosen access point
/// as if its reader had read it — 342 raw bits (from a layout or typed) or 331 decoded card.
/// </summary>
public sealed class SimulateCardReadViewModel : IValidatableObject
{
    public Guid ScpId { get; set; }

    [Required(ErrorMessage = "Choose an access point.")]
    [Display(Name = "Access point")]
    public short? AcrNumber { get; set; }

    [Display(Name = "How")]
    public SimulatedReadInput Input { get; set; } = SimulatedReadInput.Layout;

    [Display(Name = "Card layout")]
    public string? LayoutKey { get; set; }

    [Range(0, SimulatedCard.MaxFacilityCode)]
    [Display(Name = "Facility code")]
    public long? FacilityCode { get; set; }

    [Range(0, SimulatedCard.MaxCardNumber)]
    [Display(Name = "Card number")]
    public long? CardNumber { get; set; }

    [Range(1, SimulatedCard.MaxRawBits)]
    [Display(Name = "Number of bits")]
    public short? BitCount { get; set; }

    [StringLength(SimulatedCard.MaxRawHexLength + 50)]
    [Display(Name = "Bits in hex")]
    public string? RawHex { get; set; }

    [Display(Name = "Card format")]
    public short? FormatNumber { get; set; }

    /// <summary>Access points and layouts of the controller's applied configuration; filled by the controller, never posted.</summary>
    [BindNever]
    public SimulationOptionsDto? Options { get; set; }

    public static SimulateCardReadViewModel For(SimulationOptionsDto options)
    {
        var firstLayout = options.Layouts.FirstOrDefault();
        return new SimulateCardReadViewModel
        {
            ScpId = options.ScpId,
            AcrNumber = options.AccessPoints.FirstOrDefault()?.AcrNumber,
            LayoutKey = firstLayout?.Key,
            FacilityCode = firstLayout?.DefaultFacilityCode,
            FormatNumber = options.Layouts.FirstOrDefault(layout => layout.FormatNumber is not null)?.FormatNumber,
            Options = options,
        };
    }

    public SimulateCardReadDto ToDto() =>
        new(AcrNumber ?? 0, Input, LayoutKey, FacilityCode, CardNumber, BitCount, RawHex, FormatNumber);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        switch (Input)
        {
            case SimulatedReadInput.Layout:
                if (string.IsNullOrWhiteSpace(LayoutKey))
                {
                    yield return new ValidationResult("Choose a card layout.", [nameof(LayoutKey)]);
                }

                if (CardNumber is null)
                {
                    yield return new ValidationResult("Enter the card number.", [nameof(CardNumber)]);
                }

                break;
            case SimulatedReadInput.CustomBits:
                if (BitCount is null)
                {
                    yield return new ValidationResult("Enter the number of bits.", [nameof(BitCount)]);
                }

                if (string.IsNullOrWhiteSpace(RawHex))
                {
                    yield return new ValidationResult("Enter the bits in hex.", [nameof(RawHex)]);
                }

                break;
            case SimulatedReadInput.DecodedCard:
                if (FormatNumber is null)
                {
                    yield return new ValidationResult("Choose a card format.", [nameof(FormatNumber)]);
                }

                if (CardNumber is null)
                {
                    yield return new ValidationResult("Enter the card number.", [nameof(CardNumber)]);
                }

                break;
            default:
                yield return new ValidationResult("Choose how to describe the card.", [nameof(Input)]);
                break;
        }
    }
}

public static class SimulatedReadLabels
{
    public static string ToLabel(AccessControl.Domain.Enums.ControllerCommands.ControllerCommandStatus status) => status switch
    {
        AccessControl.Domain.Enums.ControllerCommands.ControllerCommandStatus.Pending => "Waiting for the controller",
        AccessControl.Domain.Enums.ControllerCommands.ControllerCommandStatus.Sent => "Sent, waiting for the answer",
        AccessControl.Domain.Enums.ControllerCommands.ControllerCommandStatus.Succeeded => "Accepted by the controller",
        _ => "Failed",
    };

    public static string ToCss(AccessControl.Domain.Enums.ControllerCommands.ControllerCommandStatus status) => status switch
    {
        AccessControl.Domain.Enums.ControllerCommands.ControllerCommandStatus.Succeeded => "success",
        AccessControl.Domain.Enums.ControllerCommands.ControllerCommandStatus.Failed => "danger",
        _ => "info",
    };
}
