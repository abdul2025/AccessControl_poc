using AccessControl.Application.Features.ControllerActivity.DTOs;
using AccessControl.Application.Features.ControllerActivity.Interfaces;

namespace AccessControl.Gateway.Services;

/// <summary>
/// The single writer of the controller activity log (docs/plans/step-9a-part1-controller-activity-log.md §3.5): reads
/// <see cref="ActivityRecorder"/>'s queue in batches of up to <see cref="MaxBatch"/> rows and stores each batch in one
/// save, so a backlog of ~50,000 transactions after a reconnect neither slows the reply loop nor floods SQL.
/// <list type="bullet">
/// <item>SQL unavailable: the batch is kept and retried with back-off (1 s doubling to 60 s); the queue grows in memory.</item>
/// <item>Gateway stopping: registered before every other hosted service, so it stops last — after the driver-stopped row
/// is queued — and drains the queue for up to <see cref="DrainTimeout"/>; what is left is logged at Error.</item>
/// </list>
/// </summary>
internal sealed partial class ActivityWriterService(
    ActivityRecorder recorder,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<ActivityWriterService> logger) : BackgroundService
{
    private const int MaxBatch = 500;
    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new List<ActivityEntry>(MaxBatch);
        try
        {
            while (await recorder.Reader.WaitToReadAsync(stoppingToken))
            {
                Fill(batch);
                await SaveWithRetryAsync(batch, stoppingToken);
                batch.Clear();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Gateway stopping: drained below, with the batch that may still be unsaved.
        }

        await DrainAsync(batch);
    }

    private void Fill(List<ActivityEntry> batch)
    {
        while (batch.Count < MaxBatch && recorder.Reader.TryRead(out var entry))
        {
            batch.Add(entry);
        }
    }

    private async Task SaveWithRetryAsync(List<ActivityEntry> batch, CancellationToken cancellationToken)
    {
        var delay = FirstRetryDelay;
        while (true)
        {
            try
            {
                await SaveAsync(batch, cancellationToken);
                return;
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                LogSaveRetry(logger, batch.Count, delay.TotalSeconds, exception);
                await Task.Delay(delay, timeProvider, cancellationToken);
                delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, MaxRetryDelay.Ticks));
            }
        }
    }

    private async Task SaveAsync(List<ActivityEntry> batch, CancellationToken cancellationToken)
    {
        var transactions = batch.Where(entry => entry.Transaction is not null).Select(entry => entry.Transaction!).ToList();
        var messages = batch.Where(entry => entry.Message is not null).Select(entry => entry.Message!).ToList();

        await using var scope = scopeFactory.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IControllerActivityService>();
        var result = await service.RecordAsync(new ControllerActivityBatchDto(transactions, messages), cancellationToken);
        LogSaved(logger, result.TransactionsAdded, result.TransactionsSkipped, result.MessagesAdded);
    }

    /// <summary>One last attempt per batch within <see cref="DrainTimeout"/>; nothing is retried after that.</summary>
    private async Task DrainAsync(List<ActivityEntry> pending)
    {
        recorder.Complete();
        while (recorder.Reader.TryRead(out var entry))
        {
            pending.Add(entry);
        }

        if (pending.Count == 0)
        {
            return;
        }

        using var timeout = new CancellationTokenSource(DrainTimeout, timeProvider);
        var saved = 0;
        try
        {
            foreach (var chunk in pending.Chunk(MaxBatch))
            {
                await SaveAsync([.. chunk], timeout.Token);
                saved += chunk.Length;
            }
        }
        catch (Exception exception)
        {
            var lost = pending.Skip(saved).ToList();
            var serials = lost.Where(entry => entry.Transaction is not null).Select(entry => entry.Transaction!.TransactionSerial).ToList();
            LogDrainFailed(
                logger,
                lost.Count(entry => entry.Transaction is not null),
                lost.Count(entry => entry.Message is not null),
                serials.Count > 0 ? $"#{serials.Min()}–#{serials.Max()}" : "none",
                exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Activity log: {Added} transaction(s) stored ({Skipped} already stored), {Messages} message(s) stored.")]
    private static partial void LogSaved(ILogger logger, int added, int skipped, int messages);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Activity log: storing {Count} row(s) failed; kept in memory, retrying in {DelaySeconds} s.")]
    private static partial void LogSaveRetry(ILogger logger, int count, double delaySeconds, Exception exception);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "Activity log: Gateway stopped with {Transactions} transaction(s) (serials {Serials}) and {Messages} message(s) not stored.")]
    private static partial void LogDrainFailed(ILogger logger, int transactions, int messages, string serials, Exception exception);
}
