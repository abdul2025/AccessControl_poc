namespace AccessControl.Application.Features.CardReads;

/// <summary>Card transaction types (SDK §11.10.4–11.10.7; wrapper enum <c>tranType</c>).</summary>
public static class CardTransactionTypes
{
    public const short CardBin = 3;
    public const short CardFull = 5;
    public const short CardId = 6;
    public const short DoubleCardFull = 21;
    public const short DoubleCardId = 22;
    public const short Int64CardFull = 37;
    public const short Int64CardId = 38;
    public const short Int64CardFullIssueCode32 = 53;

    public static bool IsCardFull(short type) => type is CardFull or DoubleCardFull or Int64CardFull or Int64CardFullIssueCode32;

    public static bool IsCardId(short type) => type is CardId or DoubleCardId or Int64CardId;

    public static bool IsCardRead(short type) => type == CardBin || IsCardFull(type) || IsCardId(type);
}
