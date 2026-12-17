namespace AccessControl.Domain.Catalog;

/// <summary>
/// Where the fields sit in a Wiegand bit stream (command 1102 with function_id 1, SDK §8.7.1). Bit 0 is the first bit
/// the reader sends; a location is the bit address of the field's most significant bit; a length of 0 means "no such
/// field". Parity: the even-parity bits (parity bit included) must sum to an even number, the odd-parity bits to an odd
/// number.
/// </summary>
public sealed record WiegandLayout(
    short Bits,
    short EvenParityLength,
    short EvenParityStart,
    short OddParityLength,
    short OddParityStart,
    short FacilityLength,
    short FacilityStart,
    short CardNumberLength,
    short CardNumberStart,
    short IssueCodeLength,
    short IssueCodeStart)
{
    /// <summary>The most bits a raw card read (3:x) carries: <c>bit_array[100]</c> (SDK §11.10.4).</summary>
    public const short MaxBits = 800;

    /// <summary>The card record stores a 4-byte card number (1105 <c>nPinDigits</c> 68, spec §6.3).</summary>
    public const short MaxCardNumberBits = 32;

    /// <summary>1102 <c>facility</c> is a 32-bit value (SDK §8.7 field 5).</summary>
    public const short MaxFacilityBits = 32;

    /// <summary>The card record stores an 8-bit issue code (1105 <c>bIssueCode</c> 1, spec §6.3).</summary>
    public const short MaxIssueCodeBits = 8;

    /// <summary>Null when the layout is usable; otherwise why not.</summary>
    public string? Validate()
    {
        if (Bits is < 1 or > MaxBits)
        {
            return $"The card must have 1 to {MaxBits} bits.";
        }

        if (CardNumberLength is < 1 or > MaxCardNumberBits)
        {
            return $"The card number must be 1 to {MaxCardNumberBits} bits (the longest this system supports).";
        }

        if (FacilityLength is < 0 or > MaxFacilityBits)
        {
            return $"The facility code can be at most {MaxFacilityBits} bits.";
        }

        if (IssueCodeLength is < 0 or > MaxIssueCodeBits)
        {
            return $"The issue code can be at most {MaxIssueCodeBits} bits (the card record stores 1 byte).";
        }

        foreach (var (name, length, start) in Fields())
        {
            if (length < 0 || start < 0)
            {
                return $"{name}: length and start cannot be negative.";
            }

            if (length > 0 && start + length > Bits)
            {
                return $"{name}: bits {start}–{start + length - 1} run past the end of a {Bits}-bit card.";
            }
        }

        return null;
    }

    private IEnumerable<(string Name, short Length, short Start)> Fields()
    {
        yield return ("Even parity", EvenParityLength, EvenParityStart);
        yield return ("Odd parity", OddParityLength, OddParityStart);
        yield return ("Facility code", FacilityLength, FacilityStart);
        yield return ("Card number", CardNumberLength, CardNumberStart);
        yield return ("Issue code", IssueCodeLength, IssueCodeStart);
    }
}

/// <summary>One of HID's documented card formats, ready to define with 1102.</summary>
/// <param name="HasFacilityCode">True when the layout has facility code bits (HID checks them; the user enters the value).</param>
public sealed record CardFormatPreset(string Key, string Name, string Description, bool HasFacilityCode, short Flags, WiegandLayout Layout);

/// <summary>
/// HID's 1102 examples (SDK §8.7.4; Getting Started ch. 05 for H10301). Only formats whose card number fits the 4-byte
/// card record are listed.
/// </summary>
public static class CardFormatPresets
{
    public static readonly CardFormatPreset H10301 = new(
        "H10301", "HID H10301 26-bit", "Standard 26-bit Wiegand: 8-bit facility code, 16-bit card number, 2 parity bits.",
        HasFacilityCode: true, Flags: 0,
        new WiegandLayout(26, 13, 0, 13, 13, 8, 1, 16, 9, 0, 0));

    public static readonly CardFormatPreset H10304 = new(
        "H10304", "HID H10304 37-bit", "37-bit Wiegand: 16-bit facility code, 19-bit card number, 2 parity bits.",
        HasFacilityCode: true, Flags: 0,
        new WiegandLayout(37, 19, 0, 19, 18, 16, 1, 19, 17, 0, 0));

    public static readonly CardFormatPreset H10302 = new(
        "H10302", "HID H10302 37-bit", "37-bit Wiegand without a facility code; the low 32 bits of the card number are used.",
        HasFacilityCode: false, Flags: CardFormatFlags.SuppressFacilityCheck,
        new WiegandLayout(37, 19, 0, 19, 18, 0, 0, 32, 4, 0, 0));

    public static readonly IReadOnlyList<CardFormatPreset> All = [H10301, H10304, H10302];

    public static CardFormatPreset? Find(string? key) =>
        All.FirstOrDefault(preset => string.Equals(preset.Key, key, StringComparison.OrdinalIgnoreCase));
}

/// <summary>1102 Wiegand <c>flags</c> bits (SDK §8.7.1 field 8).</summary>
public static class CardFormatFlags
{
    public const short StepParityByTwo = 0x0001;
    public const short SuppressFacilityCheck = 0x0002;

    /// <summary>Bits the SDK defines: 0–3, 5–11, 13, 14 (bit 4 is obsolete, 12 and 15 are not defined).</summary>
    public const short Defined = 0x6FEF;

    /// <summary>Flags that only relax checks; any other bit changes how bits are read, so a preview cannot decode it.</summary>
    public const short PreviewSafe = SuppressFacilityCheck | 0x2000;
}
