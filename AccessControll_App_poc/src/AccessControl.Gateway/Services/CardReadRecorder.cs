using AccessControl.Application.Features.CardReads.DTOs;
using AccessControl.Application.Features.CardReads.Interfaces;
using AccessControl.Infrastructure.Aero.Messages;

namespace AccessControl.Gateway.Services;

/// <summary>
/// Stores every card transaction (3:x raw, 5:x / 6:x formatted) in <c>CardReads</c> for the Web's Card reads page
/// (spec §7.4: discover the reader's card format, then confirm it decodes). Each read is saved on its own task, so the
/// reply loop never waits for the database (spec §3.5 rule 3).
/// </summary>
internal sealed partial class CardReadRecorder(
    IServiceScopeFactory scopeFactory,
    IHostApplicationLifetime lifetime,
    ILogger<CardReadRecorder> logger)
{
    public void OnTransaction(TransactionReply transaction)
    {
        if (transaction.Card is not { } card)
        {
            return;
        }

        var read = new CardReadDto(
            transaction.SerialNumber,
            transaction.OccurredAtUtc,
            transaction.ReceivedAtUtc,
            (short)transaction.SourceNumber,
            (short)transaction.TransactionType,
            (short)transaction.TransactionCode,
            card.BitCount,
            card.Bits,
            card.FormatNumber,
            card.FacilityCode,
            card.CardNumber,
            card.IssueCode);
        LogCardRead(logger, transaction.ScpNumber, transaction.SourceNumber, transaction.TransactionType, transaction.TransactionCode,
            card.BitCount, card.Bits is { } bits ? Convert.ToHexString(bits) : null, card.FormatNumber, card.FacilityCode, card.CardNumber);

        var stopping = lifetime.ApplicationStopping;
        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<ICardReadService>();
                if (!await service.RecordAsync(transaction.ScpNumber, read, stopping))
                {
                    LogNotStored(logger, transaction.ScpNumber, transaction.SerialNumber);
                }
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                // Gateway is stopping.
            }
            catch (Exception exception)
            {
                LogSaveFailed(logger, transaction.ScpNumber, transaction.SerialNumber, exception);
            }
        }, stopping);
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "SCP {DriverScpId} ACR {AcrNumber} card read [{TransactionType}:{TransactionCode}]: bits {BitCount} {RawHex}, format {FormatNumber}, facility {FacilityCode}, card {CardNumber}.")]
    private static partial void LogCardRead(ILogger logger, int driverScpId, int acrNumber, int transactionType, int transactionCode,
        short? bitCount, string? rawHex, short? formatNumber, long? facilityCode, long? cardNumber);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SCP {DriverScpId}: card read #{SerialNumber} from a controller that is not accepted and online — not stored.")]
    private static partial void LogNotStored(ILogger logger, int driverScpId, int serialNumber);

    [LoggerMessage(Level = LogLevel.Error, Message = "SCP {DriverScpId}: storing card read #{SerialNumber} failed.")]
    private static partial void LogSaveFailed(ILogger logger, int driverScpId, int serialNumber, Exception exception);
}
