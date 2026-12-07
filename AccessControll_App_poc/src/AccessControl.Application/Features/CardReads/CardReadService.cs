using AccessControl.Application.Features.CardFormats.Interfaces;
using AccessControl.Application.Features.CardReads.DTOs;
using AccessControl.Application.Features.CardReads.Interfaces;
using AccessControl.Application.Features.CardReads.Ports;
using AccessControl.Domain.Catalog;

namespace AccessControl.Application.Features.CardReads;

/// <summary>
/// Card reads (spec §7.4): how a reader's card format is discovered. Before any format is defined the controller reports
/// the raw bits (3:1); each raw read is decoded here with HID's presets and the formats already defined, so the user can
/// pick the layout whose parity checks and numbers make sense, define it and publish.
/// </summary>
public sealed class CardReadService(ICardReadRepository repository, ICardFormatService cardFormats) : ICardReadService
{
    public const int MaxTake = 200;

    public async Task<bool> RecordAsync(int driverScpId, CardReadDto read, CancellationToken cancellationToken)
    {
        if (!CardTransactionTypes.IsCardRead(read.TransactionType)
            || await repository.FindOnlineScpIdAsync(driverScpId, cancellationToken) is not { } scpId)
        {
            return false;
        }

        await repository.AddIfNewAsync(scpId, read, cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<CardReadListItemDto>> ListRecentAsync(Guid? scpId, int take, CancellationToken cancellationToken)
    {
        var reads = await repository.ListRecentAsync(scpId, Math.Clamp(take, 1, MaxTake), cancellationToken);
        if (reads.Count == 0)
        {
            return [];
        }

        var formats = await cardFormats.ListAsync(cancellationToken);
        var simulated = await repository.ListSimulatedReadsAsync(
            reads.Select(read => read.ScpId).Distinct().ToList(),
            reads.Min(read => read.Read.ReceivedAtUtc) - SimulatedReadWindow,
            cancellationToken);
        return reads
            .Select(read => new CardReadListItemDto(read.Id, read.ScpId, read.ScpName, read.ScpNumber, read.AccessPointName, read.Read,
                Matches(read.Read, formats), simulated.Any(sent => Answers(read, sent))))
            .ToList();
    }

    /// <summary>How long after a simulated read was sent its transaction is expected (the Gateway receives it within seconds).</summary>
    private static readonly TimeSpan SimulatedReadWindow = TimeSpan.FromSeconds(15);

    /// <summary><c>SentAtUtc</c> is stored just after posting, so a fast transaction can be received a moment earlier.</summary>
    private static readonly TimeSpan SentAtSlack = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The read answers the simulated read: same controller and ACR, received within <see cref="SimulatedReadWindow"/>
    /// after it was sent, and — where the read shows it — the same card: the same bits for a raw read (3:x), the same
    /// card number for a decoded simulated read.
    /// </summary>
    private static bool Answers(StoredCardReadDto read, SentSimulatedReadDto sent)
    {
        var received = read.Read.ReceivedAtUtc;
        if (read.ScpId != sent.ScpId || read.Read.AcrNumber != sent.AcrNumber
            || received < sent.SentAtUtc - SentAtSlack || received > sent.SentAtUtc + SimulatedReadWindow)
        {
            return false;
        }

        if (read.Read.TransactionType == CardTransactionTypes.CardBin)
        {
            return sent.Card is { IsRaw: true, RawHex: { } hex, BitCount: { } bitCount }
                && read.Read is { RawBits: { } rawBits, BitCount: { } readBitCount }
                && readBitCount == bitCount
                && WiegandDecoder.Bits(rawBits, readBitCount).SequenceEqual(WiegandEncoder.FromHex(hex, bitCount));
        }

        return sent.Card.IsRaw || read.Read.CardNumber is null || read.Read.CardNumber == sent.Card.CardNumber;
    }

    public Task<IReadOnlyList<CardReadScpOptionDto>> ListScpOptionsAsync(CancellationToken cancellationToken) =>
        repository.ListScpOptionsAsync(cancellationToken);

    private static IReadOnlyList<CardLayoutMatchDto> Matches(CardReadDto read, IReadOnlyList<CardFormats.DTOs.CardFormatDto> formats)
    {
        if (read.TransactionType != CardTransactionTypes.CardBin || read.RawBits is null || read.BitCount is not { } bitCount)
        {
            return [];
        }

        var bits = WiegandDecoder.Bits(read.RawBits, bitCount);
        var matches = new List<CardLayoutMatchDto>();
        foreach (var format in formats)
        {
            if (WiegandDecoder.Decode(bits, format.Layout, format.Flags) is { } reading)
            {
                matches.Add(new CardLayoutMatchDto(format.Name, PresetKey: null, format.Number, reading));
            }
        }

        // A preset already defined as a format (same layout and flags) is listed once, as that format.
        foreach (var preset in CardFormatPresets.All.Where(preset =>
                     !formats.Any(format => format.Layout == preset.Layout && format.Flags == preset.Flags)))
        {
            if (WiegandDecoder.Decode(bits, preset.Layout, preset.Flags) is { } reading)
            {
                matches.Add(new CardLayoutMatchDto(preset.Name, preset.Key, FormatNumber: null, reading));
            }
        }

        return matches;
    }
}
