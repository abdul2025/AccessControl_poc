using System.Globalization;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using AccessControl.Infrastructure.Aero.Commands;
using AccessControl.Infrastructure.Aero.Driver;
using HID.Aero.ScpdNet.Wrapper;

namespace AccessControl.Infrastructure.Aero.Sessions;

/// <summary>
/// Host-simulated card reads (docs/plans/simulate-card-read.md): the ACR handles the card as if its reader had read it,
/// per its configuration — a valid card unlocks the door. Posted to the session's driver ID.
/// <list type="bullet">
/// <item>342 (SDK §8.24, <c>CC_CARD_SIM_RAW</c>): raw bits, decoded by the controller's card formats like a reader's.</item>
/// <item>331 (SDK §8.17, <c>CC_CARD_SIM</c>): an already decoded card (format, facility code, card number, issue code).</item>
/// </list>
/// Both carry <c>e_time</c>: the controller runs the command only while its clock is before that UTC time.
/// </summary>
public sealed class CardSimulationCommands(AeroCommandWriter writer)
{
    /// <summary>
    /// How long after posting the controller may still run a simulated read. Short, so a delayed read can never open a
    /// door later; the controller clock is set by 302 on every connect and daily (spec §6.2).
    /// </summary>
    public static readonly TimeSpan Validity = TimeSpan.FromSeconds(60);

    /// <summary>331 <c>nCommand</c>: 1 = process the card data (any other value disables the command).</summary>
    public const short ProcessCardData = 1;

    /// <summary>342 <c>nCommand</c>: 1 = binary bits written as hex characters (2 / 3 = magnetic stripe nibbles, not used).</summary>
    public const short RawBinaryBitsAsHex = 1;

    /// <returns>The driver tag, or a failure when the driver refused to queue the command.</returns>
    public Result<int> Post(short driverScpId, short acrNumber, SimulatedCard card, DateTimeOffset expiresAtUtc) =>
        card.IsRaw
            ? writer.Post(driverScpId, AeroCommand.HostSimulatedCardReadRaw, Raw(driverScpId, acrNumber, card, expiresAtUtc))
            : writer.Post(driverScpId, AeroCommand.HostSimulatedCardRead, Decoded(driverScpId, acrNumber, card, expiresAtUtc));

    public static CC_CARD_SIM_RAW Raw(short scpNumber, short acrNumber, SimulatedCard card, DateTimeOffset expiresAtUtc)
    {
        var hex = card.RawHex ?? throw new ArgumentException("A raw simulated read needs its bits.", nameof(card));
        var rawData = new char[SimulatedCard.MaxRawHexLength];
        hex.CopyTo(0, rawData, 0, Math.Min(hex.Length, rawData.Length));
        return new CC_CARD_SIM_RAW
        {
            nScp = scpNumber,
            nCommand = RawBinaryBitsAsHex,
            nAcr = acrNumber,
            e_time = ExpiryTime(expiresAtUtc),
            count = card.BitCount ?? throw new ArgumentException("A raw simulated read needs its bit count.", nameof(card)),
            raw_data = rawData,
        };
    }

    public static CC_CARD_SIM Decoded(short scpNumber, short acrNumber, SimulatedCard card, DateTimeOffset expiresAtUtc) => new()
    {
        nScp = scpNumber,
        nCommand = ProcessCardData,
        nAcr = acrNumber,
        e_time = ExpiryTime(expiresAtUtc),
        nFmtNum = card.FormatNumber ?? throw new ArgumentException("A decoded simulated read needs its format number.", nameof(card)),
        nFacilityCode = checked((int)(card.FacilityCode ?? 0)),
        nCardholderId = card.CardNumber ?? throw new ArgumentException("A decoded simulated read needs its card number.", nameof(card)),
        nIssueCode = checked((int)(card.IssueCode ?? 0)),
    };

    /// <summary>The command in HID string form, for the log: field order as in SDK §8.24 / §8.17.</summary>
    public static string Describe(short scpNumber, short acrNumber, SimulatedCard card, DateTimeOffset expiresAtUtc)
    {
        var time = ExpiryTime(expiresAtUtc).ToString(CultureInfo.InvariantCulture);
        return card.IsRaw
            ? $"{(short)AeroCommand.HostSimulatedCardReadRaw} {scpNumber} {RawBinaryBitsAsHex} {acrNumber} {time} {card.BitCount} \"{card.RawHex}\""
            : $"{(short)AeroCommand.HostSimulatedCardRead} {scpNumber} {ProcessCardData} {acrNumber} {time} {card.FormatNumber} {card.FacilityCode} {card.CardNumber} {card.IssueCode}";
    }

    /// <summary><c>e_time</c>: UTC seconds since 1970, a 32-bit value in the wrapper.</summary>
    private static int ExpiryTime(DateTimeOffset expiresAtUtc) => checked((int)expiresAtUtc.ToUnixTimeSeconds());
}
