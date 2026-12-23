using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Catalog;
using HID.Aero.ScpdNet.Wrapper;

namespace AccessControl.Infrastructure.Aero.Configuration;

/// <summary>Command 1102 Card Formatter Configuration (SDK §8.7; spec §7.4).</summary>
internal static class CardFormatCommands
{
    private const short NoFormatting = 0;   // CFMT_F_NULL: disables the format number (SDK §8.7.3)
    private const short Wiegand = 1;        // CFMT_F_WGND

    /// <summary>
    /// A Wiegand format. Field for field HID's examples, e.g. H10301 facility 99:
    /// <c>1102 0 &lt;scp&gt; 0 99 0 1 0 26 13 0 13 13 8 1 16 9 0 0</c>.
    /// </summary>
    /// <remarks>
    /// Facility −1 ("not used") alone does not stop the check: bench X1100A 2026-12-23, a 331 with facility 0 on a format
    /// with facility −1 and flags 0 was rejected 5:3 "invalid facility code". So a format without a facility code also sets
    /// flags bit 1, "suppress facility code checking" (SDK §8.7).
    /// </remarks>
    public static CC_SCP_CFMT Define(short scpNumber, SnapshotCardFormat format) => new()
    {
        lastModified = 0,
        nScpID = scpNumber,
        number = format.Number,
        facility = format.FacilityCode,
        offset = format.Offset,
        function_id = Wiegand,
        arg = new SCP_CARD_FORMAT
        {
            sensor = new CardFormatWGND
            {
                flags = FlagsFor(format),
                bits = format.Bits,
                pe_ln = format.EvenParityLength,
                pe_loc = format.EvenParityStart,
                po_ln = format.OddParityLength,
                po_loc = format.OddParityStart,
                fc_ln = format.FacilityLength,
                fc_loc = format.FacilityStart,
                ch_ln = format.CardNumberLength,
                ch_loc = format.CardNumberStart,
                ic_ln = format.IssueCodeLength,
                ic_loc = format.IssueCodeStart,
            },
        },
    };

    /// <summary>The format's own flags, plus "suppress facility code checking" when it has no facility code.</summary>
    public static short FlagsFor(SnapshotCardFormat format) => format.FacilityCode < 0
        ? (short)(format.Flags | CardFormatFlags.SuppressFacilityCheck)
        : format.Flags;

    /// <summary>A format number no longer used: function_id CFMT_F_NULL disables it (SDK §8.7.3).</summary>
    public static CC_SCP_CFMT Clear(short scpNumber, short number) => new()
    {
        lastModified = 0,
        nScpID = scpNumber,
        number = number,
        facility = -1,
        offset = 0,
        function_id = NoFormatting,
        arg = new SCP_CARD_FORMAT { sensor = new CardFormatWGND() },
    };

    /// <summary>115 <c>cd_format</c>: bit n set = format n accepted at this ACR (spec §7.3; 8 formats per ACR).</summary>
    public static short Mask(IEnumerable<SnapshotCardFormat> formats) =>
        (short)formats.Aggregate(0, (mask, format) => mask | (1 << format.Number));
}
