using System.ComponentModel.DataAnnotations;
using AccessControl.Application.Features.CardFormats.DTOs;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Entities;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AccessControl.Web.Features.CardFormats.Models;

/// <summary>Create and edit share this form. Field names follow 1102 (SDK §8.7.1) so the layout can be checked against HID's examples.</summary>
public sealed class CardFormatFormViewModel
{
    [Required]
    [StringLength(CardFormat.NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Empty = the facility code is not checked (sent as −1).</summary>
    [Range(0, int.MaxValue)]
    [Display(Name = "Facility code to accept")]
    public int? FacilityCode { get; set; }

    [Range(0, int.MaxValue)]
    [Display(Name = "Card number offset")]
    public int Offset { get; set; }

    [Range(0, short.MaxValue)]
    [Display(Name = "Control flags")]
    public short Flags { get; set; }

    [Range(1, WiegandLayout.MaxBits)]
    [Display(Name = "Bits on the card")]
    public short Bits { get; set; }

    [Range(0, WiegandLayout.MaxBits)][Display(Name = "Even parity: bits")] public short EvenParityLength { get; set; }
    [Range(0, WiegandLayout.MaxBits)][Display(Name = "Even parity: from bit")] public short EvenParityStart { get; set; }
    [Range(0, WiegandLayout.MaxBits)][Display(Name = "Odd parity: bits")] public short OddParityLength { get; set; }
    [Range(0, WiegandLayout.MaxBits)][Display(Name = "Odd parity: from bit")] public short OddParityStart { get; set; }
    [Range(0, WiegandLayout.MaxFacilityBits)][Display(Name = "Facility code: bits")] public short FacilityLength { get; set; }
    [Range(0, WiegandLayout.MaxBits)][Display(Name = "Facility code: from bit")] public short FacilityStart { get; set; }
    [Range(1, WiegandLayout.MaxCardNumberBits)][Display(Name = "Card number: bits")] public short CardNumberLength { get; set; }
    [Range(0, WiegandLayout.MaxBits)][Display(Name = "Card number: from bit")] public short CardNumberStart { get; set; }
    [Range(0, WiegandLayout.MaxIssueCodeBits)][Display(Name = "Issue code: bits")] public short IssueCodeLength { get; set; }
    [Range(0, WiegandLayout.MaxBits)][Display(Name = "Issue code: from bit")] public short IssueCodeStart { get; set; }

    /// <summary>Base64 row version captured when the edit form was loaded.</summary>
    public string? RowVersion { get; set; }

    /// <summary>The preset the form started from (display only).</summary>
    [BindNever]
    public CardFormatPreset? Preset { get; set; }

    /// <summary>Set on edit: the format's number never changes.</summary>
    [BindNever]
    public short? Number { get; set; }

    public WiegandLayout Layout() => new(
        Bits, EvenParityLength, EvenParityStart, OddParityLength, OddParityStart,
        FacilityLength, FacilityStart, CardNumberLength, CardNumberStart, IssueCodeLength, IssueCodeStart);

    public CardFormatWriteDto ToDto() => new(Name, FacilityCode, Offset, Flags, Layout());

    public static CardFormatFormViewModel FromPreset(CardFormatPreset preset, int? facilityCode) =>
        From(preset.Name, facilityCode, offset: 0, preset.Flags, preset.Layout).WithPreset(preset);

    public static CardFormatFormViewModel From(CardFormatDto format) =>
        From(format.Name, format.FacilityCode, format.Offset, format.Flags, format.Layout)
            .WithEdit(format.Number, Convert.ToBase64String(format.RowVersion));

    private static CardFormatFormViewModel From(string name, int? facilityCode, int offset, short flags, WiegandLayout layout) => new()
    {
        Name = name,
        FacilityCode = facilityCode,
        Offset = offset,
        Flags = flags,
        Bits = layout.Bits,
        EvenParityLength = layout.EvenParityLength,
        EvenParityStart = layout.EvenParityStart,
        OddParityLength = layout.OddParityLength,
        OddParityStart = layout.OddParityStart,
        FacilityLength = layout.FacilityLength,
        FacilityStart = layout.FacilityStart,
        CardNumberLength = layout.CardNumberLength,
        CardNumberStart = layout.CardNumberStart,
        IssueCodeLength = layout.IssueCodeLength,
        IssueCodeStart = layout.IssueCodeStart,
    };

    private CardFormatFormViewModel WithPreset(CardFormatPreset preset)
    {
        Preset = preset;
        return this;
    }

    private CardFormatFormViewModel WithEdit(short number, string rowVersion)
    {
        Number = number;
        RowVersion = rowVersion;
        return this;
    }
}

public sealed record CardFormatListViewModel(IReadOnlyList<CardFormatDto> Formats, short? NextFreeNumber);

public sealed record CardFormatDeleteViewModel(CardFormatDto Format)
{
    public string RowVersion => Convert.ToBase64String(Format.RowVersion);
}

public static class CardFormatLabels
{
    public static string Facility(int? facilityCode, short facilityBits) => facilityCode switch
    {
        { } value => value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        null when facilityBits == 0 => "none on the card",
        null => "not checked",
    };

    public static string Field(short length, short start) => length == 0 ? "—" : $"{length} bits from bit {start}";

    public static string Parity(WiegandLayout layout) =>
        layout.EvenParityLength + layout.OddParityLength == 0
            ? "none"
            : $"even {Field(layout.EvenParityLength, layout.EvenParityStart)}; odd {Field(layout.OddParityLength, layout.OddParityStart)}";
}
