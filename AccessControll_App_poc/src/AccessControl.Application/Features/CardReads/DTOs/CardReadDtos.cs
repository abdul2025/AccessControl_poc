using AccessControl.Domain.Catalog;

namespace AccessControl.Application.Features.CardReads.DTOs;

/// <summary>
/// A card transaction as the controller reported it (stored by the Gateway; SDK §11.10.4–11.10.7):
/// <list type="bullet">
/// <item>3:x (no format matched): <see cref="BitCount"/> + <see cref="RawBits"/>.</item>
/// <item>5:x / 21:x / 37:x / 53:x (formatted, decided on the card format): format, facility code, card number, issue code.</item>
/// <item>6:x / 22:x / 38:x (formatted, decided on the card record): format and card number.</item>
/// </list>
/// <see cref="FormatNumber"/> is as reported: bits 0–6 the format, bit 7 reverse read, 127 = PIN only.
/// </summary>
public sealed record CardReadDto(
    int TransactionSerial,
    DateTimeOffset OccurredAtUtc,
    DateTimeOffset ReceivedAtUtc,
    short AcrNumber,
    short TransactionType,
    short TransactionCode,
    short? BitCount,
    byte[]? RawBits,
    short? FormatNumber,
    long? FacilityCode,
    long? CardNumber,
    long? IssueCode);

/// <summary>A stored card read with the controller and access point it came from.</summary>
/// <param name="IsSimulated">
/// It answers a simulated read sent from the app (342 / 331): the controller's transaction does not say so, so it is
/// matched by controller, access point, time and card data (docs/plans/simulate-card-read.md decision 6).
/// </param>
public sealed record CardReadListItemDto(
    long Id,
    Guid ScpId,
    string ScpName,
    short ScpNumber,
    string? AccessPointName,
    CardReadDto Read,
    IReadOnlyList<CardLayoutMatchDto> Matches,
    bool IsSimulated = false)
{
    public CardReadDescription Description { get; } = CardReadText.Describe(Read.TransactionType, Read.TransactionCode);

    public bool IsRaw => Read.TransactionType == CardTransactionTypes.CardBin;
}

/// <summary>
/// A raw read (3:x) read with a known layout: one of HID's presets or a format already defined. Shows what the format
/// would decode before it is sent.
/// </summary>
/// <param name="FormatNumber">Set for a format already defined (not yet on this controller, or its ACR has not got it).</param>
public sealed record CardLayoutMatchDto(string Name, string? PresetKey, short? FormatNumber, WiegandReading Reading);

public sealed record CardReadScpOptionDto(Guid Id, string Name, short ScpNumber);
