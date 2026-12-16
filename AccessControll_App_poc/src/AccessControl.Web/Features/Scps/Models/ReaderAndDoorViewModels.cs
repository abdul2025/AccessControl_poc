using System.ComponentModel.DataAnnotations;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AccessControl.Web.Features.Scps.Models;

/// <summary>A choice in a reader / point dropdown.</summary>
public sealed record OptionItem(Guid Id, string Text);

public sealed class ReaderFormViewModel
{
    [Required]
    [Display(Name = "SIO")]
    public Guid? SioPanelId { get; set; }

    [Required]
    [Range(0, 3)]
    [Display(Name = "Wired to")]
    public short? Number { get; set; } = 0;

    [Required]
    [StringLength(Reader.NameMaxLength)]
    [Display(Name = "Short name")]
    public string Name { get; set; } = string.Empty;

    [StringLength(Reader.DescriptionMaxLength)]
    [DataType(DataType.MultilineText)]
    [Display(Name = "Description (optional)")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Choose the reader model.")]
    [Display(Name = "Model")]
    public ReaderModel? Model { get; set; } = Reader.DefaultModel;

    [Required]
    [Display(Name = "Interface")]
    public ReaderInterface? Interface { get; set; } = ReaderInterface.Osdp;

    [Range(0, Reader.MaxOsdpAddress)]
    [Display(Name = "OSDP address")]
    public short? OsdpAddress { get; set; } = 0;

    [Display(Name = "Baud rate")]
    public OsdpBaudRate? OsdpBaudRate { get; set; } = Domain.Enums.Scps.OsdpBaudRate.Baud9600;

    [Display(Name = "Secure channel")]
    public bool SecureChannel { get; set; }

    [Display(Name = "Reader has a keypad")]
    public bool HasKeypad { get; set; }

    public string? RowVersion { get; set; }

    [BindNever]
    public string ScpDisplayName { get; set; } = string.Empty;

    [BindNever]
    public string Title { get; set; } = "Add reader";

    /// <summary>SIOs that have reader ports.</summary>
    [BindNever]
    public IReadOnlyList<OptionItem> SioOptions { get; set; } = [];

    public IEnumerable<SelectListItem> SioItems() => SioOptions.Select(option => new SelectListItem(option.Text, option.Id.ToString()));
}

public sealed class DoorFormViewModel : IValidatableObject
{
    /// <summary>The value "Outside" posts for <see cref="FromId"/>, so it is a choice and not a forgotten field.</summary>
    public static readonly Guid Outside = Guid.Empty;

    [Required]
    [Range(0, 63)]
    [Display(Name = "Access point number")]
    public short? Number { get; set; }

    [Required]
    [StringLength(Door.NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Type")]
    public AccessPointType? Type { get; set; } = AccessPointType.Door;

    [Required(ErrorMessage = "Choose where people come from, or Outside.")]
    [Display(Name = "From")]
    public Guid? FromId { get; set; }

    [Required(ErrorMessage = "Choose the location this access point leads to.")]
    [Display(Name = "Leads to")]
    public Guid? LeadsToId { get; set; }

    [Required(ErrorMessage = "Choose the purpose.")]
    [Display(Name = "Purpose")]
    public AccessPointPurpose? Purpose { get; set; }

    [Display(Name = "A badge at the exit reader means")]
    public ExitReaderMeaning? ExitMeaning { get; set; } = ExitReaderMeaning.Leaving;

    [Display(Name = "Counts for attendance")]
    public bool CountsForAttendance { get; set; }

    [Required]
    [Display(Name = "Entry reader")]
    public Guid? EntryReaderId { get; set; }

    [Display(Name = "Exit reader (optional)")]
    public Guid? ExitReaderId { get; set; }

    [Required]
    [Display(Name = "Lock relay")]
    public Guid? LockOutputId { get; set; }

    [Display(Name = "Wired to input")]
    public Guid? DoorContactInputId { get; set; }

    /// <summary>Stored on the chosen contact input (command 110); a door contact is usually normally closed.</summary>
    [Display(Name = "Contact type")]
    public InputContact? DoorContactType { get; set; } = InputContact.NormallyClosed;

    [Display(Name = "Supervised (end-of-line resistors)")]
    public bool DoorContactSupervised { get; set; }

    [Display(Name = "Wired to input")]
    public Guid? ExitButtonInputId { get; set; }

    /// <summary>Stored on the chosen exit button input (command 110); an exit button is usually normally open.</summary>
    [Display(Name = "Contact type")]
    public InputContact? ExitButtonType { get; set; } = InputContact.NormallyOpen;

    [Display(Name = "Supervised (end-of-line resistors)")]
    public bool ExitButtonSupervised { get; set; }

    [Required]
    [Range(1, Door.MaxStrikeSeconds)]
    [Display(Name = "Unlock time minimum (s)")]
    public short? StrikeMinSeconds { get; set; } = Door.DefaultStrikeMinSeconds;

    [Required]
    [Range(1, Door.MaxStrikeSeconds)]
    [Display(Name = "Unlock time maximum (s)")]
    public short? StrikeMaxSeconds { get; set; } = Door.DefaultStrikeMaxSeconds;

    [Required]
    [Range(1, Door.MaxHeldOpenSeconds)]
    [Display(Name = "Held-open alarm after (s)")]
    public short? HeldOpenSeconds { get; set; } = Door.DefaultHeldOpenSeconds;

    [Required]
    [Display(Name = "Access mode")]
    public DoorAccessMode? AccessMode { get; set; } = DoorAccessMode.CardOnly;

    /// <summary>Mode of the exit reader's own ACR; used only when an exit reader is chosen (SDK §8.2).</summary>
    [Display(Name = "Exit reader access mode")]
    public DoorAccessMode? ExitAccessMode { get; set; } = Door.DefaultExitAccessMode;

    public string? RowVersion { get; set; }

    /// <summary>The form was pre-filled with the standard layout ("Standard door").</summary>
    [BindNever]
    public bool IsStandardLayout { get; set; }

    /// <summary>What the standard layout could not fill, and wiring reminders.</summary>
    [BindNever]
    public IReadOnlyList<string> StandardLayoutNotes { get; set; } = [];

    [BindNever]
    public string ScpDisplayName { get; set; } = string.Empty;

    [BindNever]
    public string Title { get; set; } = "Add access point";

    [BindNever]
    public IReadOnlyList<OptionItem> ReaderOptions { get; set; } = [];

    [BindNever]
    public IReadOnlyList<OptionItem> RelayOptions { get; set; } = [];

    [BindNever]
    public IReadOnlyList<OptionItem> InputOptions { get; set; } = [];

    /// <summary>The controller's site and everything inside it.</summary>
    [BindNever]
    public IReadOnlyList<AccessControl.Application.Features.Scps.DTOs.ScpLocationOptionDto> LocationOptions { get; set; } = [];

    /// <summary>Generated name for the chosen <see cref="LeadsToId"/>; empty until one is chosen.</summary>
    public string? Code() => LocationOptions.FirstOrDefault(option => option.Id == LeadsToId)?.NextCode;

    public static IEnumerable<SelectListItem> Items(IEnumerable<OptionItem> options) =>
        options.Select(option => new SelectListItem(option.Text, option.Id.ToString()));

    /// <summary>Quick field-level feedback; the domain enforces the same rules.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ExitReaderId is not null && ExitReaderId == EntryReaderId)
        {
            yield return new ValidationResult("Entry and exit readers must be different.", [nameof(ExitReaderId)]);
        }

        if (FromId is not null && FromId == LeadsToId)
        {
            yield return new ValidationResult("Choose a different location: an access point connects two.", [nameof(FromId)]);
        }

        if (ExitReaderId is not null && ExitMeaning == ExitReaderMeaning.EnteringFrom && FromId == Outside)
        {
            yield return new ValidationResult("From is Outside, so the exit reader can only mean leaving.", [nameof(ExitMeaning)]);
        }

        if (DoorContactInputId is not null && DoorContactInputId == ExitButtonInputId)
        {
            yield return new ValidationResult("The door contact and the exit button must be different inputs.", [nameof(ExitButtonInputId)]);
        }

        if (StrikeMinSeconds is { } min && StrikeMaxSeconds is { } max && max < min)
        {
            yield return new ValidationResult("Maximum cannot be shorter than minimum.", [nameof(StrikeMaxSeconds)]);
        }
    }
}

/// <summary>Confirmation for removing a reader or a door.</summary>
public sealed record RemoveItemViewModel(
    Guid ScpId,
    string ScpDisplayName,
    string Title,
    string Summary,
    string? BlockedReason,
    string RowVersion);
