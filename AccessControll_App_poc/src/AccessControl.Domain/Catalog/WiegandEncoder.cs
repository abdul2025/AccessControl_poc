namespace AccessControl.Domain.Catalog;

/// <summary>
/// Builds the bits of a plain Wiegand card from its values: the inverse of <see cref="WiegandDecoder"/>, with the same
/// layout rules (bit 0 first, field locations = most significant bit). Used to simulate a raw card read (command 342,
/// docs/plans/simulate-card-read.md). The even parity bit is the first bit of the even-parity range, the odd parity bit
/// the last bit of the odd-parity range, as in HID's formats; the result is always checked by decoding it back.
/// </summary>
public static class WiegandEncoder
{
    /// <returns>Null when <paramref name="bits"/> holds the card; otherwise why it cannot be built.</returns>
    public static string? TryEncode(
        WiegandLayout layout,
        short flags,
        long? facilityCode,
        long cardNumber,
        long? issueCode,
        out bool[] bits)
    {
        bits = [];
        if (layout.Validate() is { } invalid)
        {
            return invalid;
        }

        if ((flags & ~CardFormatFlags.PreviewSafe) != 0)
        {
            return "This format uses 1102 flags that change how bits are read; enter the bits yourself.";
        }

        if (layout.FacilityLength > 0 && facilityCode is null)
        {
            return "This layout has a facility code: enter it.";
        }

        var encoded = new bool[layout.Bits];
        var fieldError = Put(encoded, layout.FacilityStart, layout.FacilityLength, facilityCode ?? 0, "facility code")
            ?? Put(encoded, layout.CardNumberStart, layout.CardNumberLength, cardNumber, "card number")
            ?? Put(encoded, layout.IssueCodeStart, layout.IssueCodeLength, issueCode ?? 0, "issue code");
        if (fieldError is not null)
        {
            return fieldError;
        }

        if (layout.EvenParityLength > 0)
        {
            var parityBit = layout.EvenParityStart;
            encoded[parityBit] = false;
            encoded[parityBit] = Ones(encoded, layout.EvenParityStart, layout.EvenParityLength) % 2 == 1;
        }

        if (layout.OddParityLength > 0)
        {
            var parityBit = layout.OddParityStart + layout.OddParityLength - 1;
            encoded[parityBit] = false;
            encoded[parityBit] = Ones(encoded, layout.OddParityStart, layout.OddParityLength) % 2 == 0;
        }

        // A parity bit inside a field or inside the other parity range would break the card: decode it back to be sure.
        var reading = WiegandDecoder.Decode(encoded, layout, flags);
        if (reading is null
            || !reading.ParityOk
            || reading.CardNumber != cardNumber
            || (layout.FacilityLength > 0 && reading.FacilityCode != facilityCode)
            || (layout.IssueCodeLength > 0 && reading.IssueCode != (issueCode ?? 0)))
        {
            return "This layout's parity bits overlap its fields, so its bits cannot be built here; enter the bits yourself.";
        }

        bits = encoded;
        return null;
    }

    /// <summary>The bits as hex, first bit = most significant bit of the first character, the last character zero-padded.</summary>
    public static string ToHex(IReadOnlyList<bool> bits)
    {
        var characters = new char[(bits.Count + 3) / 4];
        for (var index = 0; index < characters.Length; index++)
        {
            var nibble = 0;
            for (var bit = 0; bit < 4; bit++)
            {
                var position = (index * 4) + bit;
                nibble = (nibble << 1) | (position < bits.Count && bits[position] ? 1 : 0);
            }

            characters[index] = "0123456789ABCDEF"[nibble];
        }

        return new string(characters);
    }

    /// <summary>The first <paramref name="bitCount"/> bits of a hex string written by <see cref="ToHex"/>.</summary>
    public static bool[] FromHex(string hex, int bitCount)
    {
        var count = Math.Clamp(bitCount, 0, hex.Length * 4);
        var bits = new bool[count];
        for (var index = 0; index < count; index++)
        {
            var nibble = Convert.ToInt32(hex[index / 4].ToString(), 16);
            bits[index] = (nibble & (0x8 >> (index % 4))) != 0;
        }

        return bits;
    }

    private static string? Put(bool[] bits, int start, int length, long value, string name)
    {
        if (length == 0)
        {
            return null;
        }

        if (value < 0 || (length < 63 && value >= 1L << length))
        {
            return $"The {name} must be 0 to {(1L << length) - 1} in a {length}-bit field.";
        }

        for (var index = 0; index < length; index++)
        {
            bits[start + index] = ((value >> (length - 1 - index)) & 1) == 1;
        }

        return null;
    }

    private static int Ones(bool[] bits, int start, int length)
    {
        var ones = 0;
        for (var index = start; index < start + length; index++)
        {
            ones += bits[index] ? 1 : 0;
        }

        return ones;
    }
}
