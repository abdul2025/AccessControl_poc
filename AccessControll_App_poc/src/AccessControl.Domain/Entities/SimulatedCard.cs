using AccessControl.Domain.Common.Results;

namespace AccessControl.Domain.Entities;

/// <summary>
/// The card a host-simulated read presents to an ACR (docs/plans/simulate-card-read.md): either raw bits for command
/// 342 (SDK §8.24, <c>CC_CARD_SIM_RAW</c>) or an already decoded card for command 331 (SDK §8.17, <c>CC_CARD_SIM</c>).
/// </summary>
public sealed record SimulatedCard
{
    /// <summary>342 <c>raw_data</c> holds 100 characters; one hex character carries 4 bits.</summary>
    public const int MaxRawHexLength = 100;

    public const short MaxRawBits = MaxRawHexLength * 4;

    /// <summary>The card record stores a 4-byte card number (1105, spec §6.3).</summary>
    public const long MaxCardNumber = uint.MaxValue;

    /// <summary>331 <c>nFacilityCode</c> is a 32-bit signed value in the wrapper.</summary>
    public const long MaxFacilityCode = int.MaxValue;

    /// <summary>The card record stores an 8-bit issue code (1105, spec §6.3).</summary>
    public const long MaxIssueCode = byte.MaxValue;

    private SimulatedCard()
    {
    }

    /// <summary>Set for a raw read (342).</summary>
    public short? BitCount { get; private init; }

    /// <summary>The bits as hex, first bit = most significant bit of the first character, zero-padded (342).</summary>
    public string? RawHex { get; private init; }

    /// <summary>Set for a decoded read (331).</summary>
    public short? FormatNumber { get; private init; }

    public long? FacilityCode { get; private init; }
    public long? CardNumber { get; private init; }
    public long? IssueCode { get; private init; }

    public bool IsRaw => RawHex is not null;

    /// <param name="hex">Hex characters (spaces allowed); exactly as many as <paramref name="bitCount"/> needs.</param>
    public static Result<SimulatedCard> Raw(short bitCount, string? hex)
    {
        if (bitCount is < 1 or > MaxRawBits)
        {
            return Invalid($"A simulated raw read has 1 to {MaxRawBits} bits.");
        }

        var normalized = string.Concat((hex ?? string.Empty).Where(character => !char.IsWhiteSpace(character))).ToUpperInvariant();
        var expectedLength = (bitCount + 3) / 4;
        if (normalized.Length != expectedLength)
        {
            return Invalid($"{bitCount} bits are {expectedLength} hex characters (the last one padded with zeros); {normalized.Length} were given.");
        }

        if (!normalized.All(Uri.IsHexDigit))
        {
            return Invalid("The bits must be written in hex: 0–9 and A–F.");
        }

        return Result<SimulatedCard>.Success(new SimulatedCard { BitCount = bitCount, RawHex = normalized });
    }

    public static Result<SimulatedCard> Decoded(short formatNumber, long facilityCode, long cardNumber, long issueCode)
    {
        if (formatNumber is < CardFormat.MinNumber or > CardFormat.MaxNumber)
        {
            return Invalid($"A card format number is {CardFormat.MinNumber}–{CardFormat.MaxNumber}.");
        }

        if (facilityCode is < 0 or > MaxFacilityCode)
        {
            return Invalid($"The facility code is 0 to {MaxFacilityCode}.");
        }

        if (cardNumber is < 0 or > MaxCardNumber)
        {
            return Invalid($"The card number is 0 to {MaxCardNumber} (the largest this system supports).");
        }

        if (issueCode is < 0 or > MaxIssueCode)
        {
            return Invalid($"The issue code is 0 to {MaxIssueCode}.");
        }

        return Result<SimulatedCard>.Success(new SimulatedCard
        {
            FormatNumber = formatNumber,
            FacilityCode = facilityCode,
            CardNumber = cardNumber,
            IssueCode = issueCode,
        });
    }

    /// <summary>Rebuilds a stored card; null when the columns hold none (a command of another kind).</summary>
    public static SimulatedCard? FromStored(short? bitCount, string? rawHex, short? formatNumber, long? facilityCode, long? cardNumber, long? issueCode) =>
        rawHex is not null && bitCount is not null
            ? new SimulatedCard { BitCount = bitCount, RawHex = rawHex }
            : formatNumber is not null && cardNumber is not null
                ? new SimulatedCard { FormatNumber = formatNumber, FacilityCode = facilityCode ?? 0, CardNumber = cardNumber, IssueCode = issueCode ?? 0 }
                : null;

    /// <summary>For lists and logs: "26 bits 0A2B3C4" or "format 0, facility 10, card 1234".</summary>
    public string Describe() => IsRaw
        ? $"{BitCount} bits {RawHex}"
        : $"format {FormatNumber}, facility {FacilityCode}, card {CardNumber}{(IssueCode is > 0 ? $", issue code {IssueCode}" : "")}";

    private static Result<SimulatedCard> Invalid(string message) =>
        Result<SimulatedCard>.Failure(ControllerCommand.ValidationErrorCode, message);
}
