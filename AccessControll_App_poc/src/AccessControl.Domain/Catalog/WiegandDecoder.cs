namespace AccessControl.Domain.Catalog;

/// <summary>What a layout reads out of a raw card read.</summary>
/// <param name="ParityOk">Both parity checks pass (a layout without parity bits counts as passing).</param>
public sealed record WiegandReading(bool ParityOk, long? FacilityCode, long CardNumber, long? IssueCode);

/// <summary>
/// Reads a raw card read (3:x: bit count + bytes, first bit = 0x80 of byte 0, SDK §11.10.4) with a layout, the way the
/// controller would for a plain Wiegand format. Used to preview a format before it is sent; the controller remains the
/// judge (5:x / 6:x after publishing).
/// </summary>
public static class WiegandDecoder
{
    /// <summary>The first <paramref name="bitCount"/> bits of <paramref name="data"/>, most significant bit first.</summary>
    public static bool[] Bits(byte[] data, int bitCount)
    {
        var count = Math.Clamp(bitCount, 0, data.Length * 8);
        var bits = new bool[count];
        for (var index = 0; index < count; index++)
        {
            bits[index] = (data[index / 8] & (0x80 >> (index % 8))) != 0;
        }

        return bits;
    }

    /// <summary>
    /// Null when the layout does not fit the read (other bit count) or uses flags that change how bits are read
    /// (reverse, corporate card, special parity…), which this preview does not model.
    /// </summary>
    public static WiegandReading? Decode(IReadOnlyList<bool> bits, WiegandLayout layout, short flags)
    {
        if (bits.Count != layout.Bits || layout.Validate() is not null || (flags & ~CardFormatFlags.PreviewSafe) != 0)
        {
            return null;
        }

        var evenOk = layout.EvenParityLength == 0 || Ones(bits, layout.EvenParityStart, layout.EvenParityLength) % 2 == 0;
        var oddOk = layout.OddParityLength == 0 || Ones(bits, layout.OddParityStart, layout.OddParityLength) % 2 == 1;

        return new WiegandReading(
            evenOk && oddOk,
            layout.FacilityLength > 0 ? Value(bits, layout.FacilityStart, layout.FacilityLength) : null,
            Value(bits, layout.CardNumberStart, layout.CardNumberLength),
            layout.IssueCodeLength > 0 ? Value(bits, layout.IssueCodeStart, layout.IssueCodeLength) : null);
    }

    private static int Ones(IReadOnlyList<bool> bits, int start, int length)
    {
        var ones = 0;
        for (var index = start; index < start + length; index++)
        {
            ones += bits[index] ? 1 : 0;
        }

        return ones;
    }

    private static long Value(IReadOnlyList<bool> bits, int start, int length)
    {
        long value = 0;
        for (var index = start; index < start + length; index++)
        {
            value = (value << 1) | (bits[index] ? 1L : 0L);
        }

        return value;
    }
}
