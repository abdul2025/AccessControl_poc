namespace AccessControl.Application.Features.CardReads;

public enum CardReadOutcome
{
    Granted = 1,
    Denied = 2,
    Pending = 3,
}

/// <param name="Special">The read used a format with the "special" flag (transaction code + 64, SDK §8.7.3).</param>
public sealed record CardReadDescription(CardReadOutcome Outcome, string Text, bool Special);

/// <summary>
/// Plain-language text for card transaction codes (SDK §11.10.4 3:x, §11.10.6 5:x family, §11.10.7 6:x family).
/// </summary>
public static class CardReadText
{
    private const int SpecialFormatOffset = 64;

    private static readonly IReadOnlyDictionary<int, (CardReadOutcome, string)> Raw = new Dictionary<int, (CardReadOutcome, string)>
    {
        [1] = (CardReadOutcome.Denied, "No card format matches the bits read"),
        [2] = (CardReadOutcome.Granted, "Granted although no card format matches (access point unlocked)"),
    };

    private static readonly IReadOnlyDictionary<int, (CardReadOutcome, string)> Full = new Dictionary<int, (CardReadOutcome, string)>
    {
        [1] = (CardReadOutcome.Denied, "Access point is locked"),
        [2] = (CardReadOutcome.Granted, "Access point is unlocked"),
        [3] = (CardReadOutcome.Denied, "Wrong facility code"),
        [4] = (CardReadOutcome.Denied, "Wrong facility code extension"),
        [5] = (CardReadOutcome.Denied, "Not in the card file"),
        [6] = (CardReadOutcome.Denied, "Wrong issue code"),
        [7] = (CardReadOutcome.Granted, "Facility code verified, door not used"),
        [8] = (CardReadOutcome.Granted, "Facility code verified, door used"),
        [9] = (CardReadOutcome.Denied, "Asked the host, no answer in time"),
        [10] = (CardReadOutcome.Pending, "Waiting for the host's answer"),
        [11] = (CardReadOutcome.Denied, "Too many denied reads"),
        [12] = (CardReadOutcome.Denied, "Host denied"),
        [13] = (CardReadOutcome.Denied, "Airlock busy"),
        [16] = (CardReadOutcome.Granted, "Granted from cache, not in the card file"),
    };

    private static readonly IReadOnlyDictionary<int, (CardReadOutcome, string)> Id = new Dictionary<int, (CardReadOutcome, string)>
    {
        [1] = (CardReadOutcome.Denied, "Card is not active"),
        [2] = (CardReadOutcome.Denied, "Before the activation date"),
        [3] = (CardReadOutcome.Denied, "After the expiry date"),
        [4] = (CardReadOutcome.Denied, "Outside the schedule"),
        [5] = (CardReadOutcome.Denied, "Wrong PIN"),
        [6] = (CardReadOutcome.Denied, "Anti-passback violation"),
        [7] = (CardReadOutcome.Granted, "Anti-passback violation, door not used"),
        [8] = (CardReadOutcome.Granted, "Anti-passback violation, door used"),
        [9] = (CardReadOutcome.Denied, "Duress code"),
        [10] = (CardReadOutcome.Granted, "Duress, door used"),
        [11] = (CardReadOutcome.Granted, "Duress, door not used"),
        [12] = (CardReadOutcome.Granted, "Door not used"),
        [13] = (CardReadOutcome.Granted, "Door used"),
        [14] = (CardReadOutcome.Denied, "No access level for this access point"),
        [15] = (CardReadOutcome.Denied, "Second card not presented"),
        [16] = (CardReadOutcome.Denied, "Occupancy limit reached"),
        [17] = (CardReadOutcome.Denied, "Area not enabled"),
        [18] = (CardReadOutcome.Denied, "Use limit reached"),
        [21] = (CardReadOutcome.Granted, "Granted, door used / not used follows"),
        [24] = (CardReadOutcome.Denied, "No escort card presented"),
        [29] = (CardReadOutcome.Denied, "Airlock busy"),
        [30] = (CardReadOutcome.Denied, "Card and PIN sequence not completed"),
        [31] = (CardReadOutcome.Granted, "Double-card event"),
        [32] = (CardReadOutcome.Granted, "Double-card event while locked / unlocked"),
        [39] = (CardReadOutcome.Pending, "Needs an escort, waiting for the escort card"),
        [40] = (CardReadOutcome.Denied, "Below the minimum occupancy"),
        [41] = (CardReadOutcome.Denied, "Card pending at another reader"),
        [42] = (CardReadOutcome.Granted, "Known card granted from cache"),
        [43] = (CardReadOutcome.Denied, "Known card denied from cache"),
    };

    public static CardReadDescription Describe(short type, short code)
    {
        var table = type == CardTransactionTypes.CardBin ? Raw
            : CardTransactionTypes.IsCardFull(type) ? Full
            : CardTransactionTypes.IsCardId(type) ? Id
            : null;
        if (table is null)
        {
            return new CardReadDescription(CardReadOutcome.Pending, $"Transaction {type}:{code}", Special: false);
        }

        var special = type != CardTransactionTypes.CardBin && code > SpecialFormatOffset;
        var baseCode = special ? code - SpecialFormatOffset : code;
        return table.TryGetValue(baseCode, out var entry)
            ? new CardReadDescription(entry.Item1, entry.Item2, special)
            : new CardReadDescription(CardReadOutcome.Pending, $"Code {type}:{code}", special);
    }

    /// <summary>"Format 0", "Format 1 (reverse read)", "PIN only".</summary>
    public static string? Format(short? reported) => reported switch
    {
        null => null,
        { } value when (value & 0x7F) == 127 => "PIN only",
        { } value => $"Format {value & 0x7F}{((value & 0x80) != 0 ? " (reverse read)" : string.Empty)}",
    };
}
