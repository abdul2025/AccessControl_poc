using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Entities;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Domain.Entities;

/// <summary>
/// A card format (command 1102, Wiegand): how a controller turns the bits a reader sends into facility code, card
/// number and issue code (spec §7.4). System-wide: every controller gets every format under the same number, and every
/// ACR accepts all of them (115 <c>cd_format</c> bitmap). The number is allocated by the host and never changes.
/// </summary>
public sealed class CardFormat : AuditableEntity, IHasDisplayName
{
    public const string ValidationErrorCode = "CardFormat.Validation";
    public const int NameMaxLength = 100;

    /// <summary>1102 <c>number</c> 0–7 (SDK §8.7 field 4); 115 <c>cd_format</c> is a bitmap of these (spec §7.3).</summary>
    public const short MinNumber = 0;
    public const short MaxNumber = 7;

    /// <summary>1102 <c>facility</c> when the facility code is not checked (SDK §8.7 field 5).</summary>
    public const int FacilityNotUsed = -1;

    private CardFormat()
    {
    }

    public short Number { get; private set; }
    public string Name { get; private set; } = null!;

    /// <summary>The facility code the controller checks; null = not checked (sent as −1).</summary>
    public int? FacilityCode { get; private set; }

    /// <summary>Added to the card number read (SDK §8.7 field 6). 0 for every preset.</summary>
    public int Offset { get; private set; }

    public short Flags { get; private set; }
    public short Bits { get; private set; }
    public short EvenParityLength { get; private set; }
    public short EvenParityStart { get; private set; }
    public short OddParityLength { get; private set; }
    public short OddParityStart { get; private set; }
    public short FacilityLength { get; private set; }
    public short FacilityStart { get; private set; }
    public short CardNumberLength { get; private set; }
    public short CardNumberStart { get; private set; }
    public short IssueCodeLength { get; private set; }
    public short IssueCodeStart { get; private set; }

    public string DisplayName => Name;

    public WiegandLayout Layout() => new(
        Bits, EvenParityLength, EvenParityStart, OddParityLength, OddParityStart,
        FacilityLength, FacilityStart, CardNumberLength, CardNumberStart, IssueCodeLength, IssueCodeStart);

    public static Result<CardFormat> Create(short number, string name, int? facilityCode, int offset, short flags, WiegandLayout layout)
    {
        if (number is < MinNumber or > MaxNumber)
        {
            return Result<CardFormat>.Failure(ValidationErrorCode, $"A card format number is {MinNumber}–{MaxNumber}.");
        }

        var format = new CardFormat { Number = number };
        var result = format.Apply(name, facilityCode, offset, flags, layout);

        return result.IsSuccess
            ? Result<CardFormat>.Success(format)
            : Result<CardFormat>.Failure(result.ErrorCode!, result.ErrorMessage!);
    }

    public Result Update(string name, int? facilityCode, int offset, short flags, WiegandLayout layout) =>
        Apply(name, facilityCode, offset, flags, layout);

    public static string NormalizeName(string? name) => (name ?? string.Empty).Trim();

    private Result Apply(string name, int? facilityCode, int offset, short flags, WiegandLayout layout)
    {
        var trimmedName = NormalizeName(name);
        if (trimmedName.Length is 0 or > NameMaxLength)
        {
            return Invalid($"Name is required and must be at most {NameMaxLength} characters.");
        }

        if (layout.Validate() is { } layoutError)
        {
            return Invalid(layoutError);
        }

        if (facilityCode is { } facility)
        {
            if (layout.FacilityLength == 0)
            {
                return Invalid("A facility code can only be checked when the layout has facility code bits.");
            }

            // A field of n bits holds 0 … 2^n − 1; 1102 facility is a signed 32-bit value.
            var largest = Math.Min((1L << layout.FacilityLength) - 1, int.MaxValue);
            if (facility < 0 || facility > largest)
            {
                return Invalid($"The facility code must be 0–{largest} for {layout.FacilityLength} facility bits.");
            }
        }

        if (offset < 0)
        {
            return Invalid("The card number offset cannot be negative.");
        }

        if ((flags & ~CardFormatFlags.Defined) != 0 || flags < 0)
        {
            return Invalid("The flags contain bits the SDK does not define for Wiegand formats.");
        }

        Name = trimmedName;
        FacilityCode = facilityCode;
        Offset = offset;
        Flags = flags;
        Bits = layout.Bits;
        EvenParityLength = layout.EvenParityLength;
        EvenParityStart = layout.EvenParityStart;
        OddParityLength = layout.OddParityLength;
        OddParityStart = layout.OddParityStart;
        FacilityLength = layout.FacilityLength;
        FacilityStart = layout.FacilityStart;
        CardNumberLength = layout.CardNumberLength;
        CardNumberStart = layout.CardNumberStart;
        IssueCodeLength = layout.IssueCodeLength;
        IssueCodeStart = layout.IssueCodeStart;

        return Result.Success();
    }

    private static Result Invalid(string message) => Result.Failure(ValidationErrorCode, message);
}
