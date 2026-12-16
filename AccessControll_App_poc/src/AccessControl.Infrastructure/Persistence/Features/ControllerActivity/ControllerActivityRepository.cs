using AccessControl.Application.Features.ControllerActivity;
using AccessControl.Application.Features.ControllerActivity.DTOs;
using AccessControl.Application.Features.ControllerActivity.Ports;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.ControllerActivity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Infrastructure.Persistence.Features.Scps;

namespace AccessControl.Infrastructure.Persistence.Features.ControllerActivity;

internal sealed class ControllerActivityRepository(AccessControlDbContext dbContext) : IControllerActivityRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public async Task<ControllerActivityRecordResultDto> AddNewAsync(ControllerActivityBatchDto batch, CancellationToken cancellationToken)
    {
        var fresh = await NewTransactionsAsync(batch.Transactions, cancellationToken);
        dbContext.Set<ControllerTransactionRecord>().AddRange(fresh.Select(ToRecord));
        dbContext.Set<DriverMessageRecord>().AddRange(batch.Messages.Select(ToRecord));

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return new ControllerActivityRecordResultDto(fresh.Count, batch.Transactions.Count - fresh.Count, batch.Messages.Count);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation })
        {
            // Only one Gateway writes, so this needs a second writer on the same database: save row by row instead.
            dbContext.ChangeTracker.Clear();
            return await AddOneByOneAsync(fresh, batch.Messages, batch.Transactions.Count, cancellationToken);
        }
    }

    public async Task<IReadOnlyList<ControllerTransactionListItemDto>> ListTransactionsAsync(
        ControllerActivityFilterDto filter, int skip, int take, CancellationToken cancellationToken)
    {
        var query = dbContext.Set<ControllerTransactionRecord>().AsNoTracking();
        if (filter.ScpId is { } scpId)
        {
            query = query.Where(transaction => transaction.ScpId == scpId);
        }

        if (filter.FromUtc is { } fromUtc)
        {
            query = query.Where(transaction => transaction.ReceivedAtUtc >= fromUtc);
        }

        if (filter.ToUtc is { } toUtc)
        {
            query = query.Where(transaction => transaction.ReceivedAtUtc <= toUtc);
        }

        if (filter.TransactionType is { } type)
        {
            query = query.Where(transaction => transaction.TransactionType == type);
        }

        if (filter.SourceGroup is { } group)
        {
            var grouped = TransactionSources.GroupedTypes;
            var types = TransactionSources.TypesOf(group);
            query = group == TransactionSourceGroup.Other
                ? query.Where(transaction => !grouped.Contains(transaction.SourceType))
                : query.Where(transaction => types.Contains(transaction.SourceType));
        }

        var rows = await query
            .OrderByDescending(transaction => transaction.Id)
            .Skip(skip)
            .Take(take)
            .LeftJoin(
                dbContext.Scps.IgnoreQueryFilters(),
                transaction => transaction.ScpId,
                scp => (Guid?)scp.Id,
                (transaction, scp) => new { Transaction = transaction, Name = scp == null ? null : scp.Name, Number = scp == null ? (short?)null : scp.ScpNumber })
            .OrderByDescending(row => row.Transaction.Id)
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new ControllerTransactionListItemDto(row.Transaction.Id, row.Name, row.Number, ToDto(row.Transaction)))
            .ToList();
    }

    public async Task<IReadOnlyList<DriverMessageListItemDto>> ListMessagesAsync(
        ControllerActivityFilterDto filter, int skip, int take, CancellationToken cancellationToken)
    {
        var query = dbContext.Set<DriverMessageRecord>().AsNoTracking();
        if (filter.ScpId is { } scpId)
        {
            query = query.Where(message => message.ScpId == scpId);
        }

        if (filter.FromUtc is { } fromUtc)
        {
            query = query.Where(message => message.ReceivedAtUtc >= fromUtc);
        }

        if (filter.ToUtc is { } toUtc)
        {
            query = query.Where(message => message.ReceivedAtUtc <= toUtc);
        }

        if (filter.Kind is { } kind)
        {
            query = query.Where(message => message.Kind == kind);
        }
        else if (!filter.IncludeStatusReplies)
        {
            query = query.Where(message => message.Kind != DriverMessageKind.StatusReply);
        }

        if (filter.ProblemsOnly)
        {
            query = query.Where(message => message.IsProblem);
        }

        var rows = await query
            .OrderByDescending(message => message.Id)
            .Skip(skip)
            .Take(take)
            .LeftJoin(
                dbContext.Scps.IgnoreQueryFilters(),
                message => message.ScpId,
                scp => (Guid?)scp.Id,
                (message, scp) => new { Message = message, Name = scp == null ? null : scp.Name, Number = scp == null ? (short?)null : scp.ScpNumber })
            .OrderByDescending(row => row.Message.Id)
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new DriverMessageListItemDto(row.Message.Id, row.Name, row.Number, ToDto(row.Message)))
            .ToList();
    }

    public async Task<IReadOnlyList<ControllerActivityScpOptionDto>> ListScpOptionsAsync(CancellationToken cancellationToken) =>
        await dbContext.Scps
            .AsNoTracking()
            .OrderBy(scp => scp.ScpNumber)
            .Select(scp => new ControllerActivityScpOptionDto(scp.Id, scp.Name, scp.ScpNumber))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TransactionTypeOptionDto>> ListTransactionTypesAsync(CancellationToken cancellationToken)
    {
        // Sorted on the grouped columns, then mapped: EF cannot order by a member of a DTO built inside the query.
        var types = await dbContext.Set<ControllerTransactionRecord>()
            .AsNoTracking()
            .GroupBy(transaction => transaction.TransactionType)
            .Select(group => new { Type = group.Key, Name = group.Max(transaction => transaction.TransactionTypeName) })
            .OrderBy(type => type.Type)
            .ToListAsync(cancellationToken);
        return types.Select(type => new TransactionTypeOptionDto(type.Type, type.Name)).ToList();
    }

    public async Task<IReadOnlyList<PublishedSnapshotDto>> ListPublishedSnapshotsAsync(
        IReadOnlyCollection<Guid> scpIds, DateTimeOffset notAfterUtc, CancellationToken cancellationToken) =>
        await dbContext.Set<ScpConfigVersion>()
            .AsNoTracking()
            .Where(version => scpIds.Contains(version.ScpId) && version.PublishedAtUtc <= notAfterUtc)
            .Select(version => new PublishedSnapshotDto(version.ScpId, version.Version, version.PublishedAtUtc, version.SnapshotJson))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// The batch's transactions minus those already stored and minus repeats inside the batch. Attributed rows match on
    /// (controller record, serial, time) — the unique index — and unattributed ones on (driver SCP ID, serial, time).
    /// </summary>
    private async Task<List<ControllerTransactionDto>> NewTransactionsAsync(
        IReadOnlyList<ControllerTransactionDto> transactions, CancellationToken cancellationToken)
    {
        if (transactions.Count == 0)
        {
            return [];
        }

        var distinct = transactions.DistinctBy(Key).ToList();
        var serials = distinct.Select(transaction => transaction.TransactionSerial).Distinct().ToList();
        var scpIds = distinct.Where(transaction => transaction.ScpId is not null).Select(transaction => transaction.ScpId!.Value).Distinct().ToList();
        var driverNumbers = distinct.Where(transaction => transaction.ScpId is null).Select(transaction => transaction.DriverScpNumber).Distinct().ToList();

        var existing = new HashSet<(Guid?, int, int, DateTimeOffset)>();
        if (scpIds.Count > 0)
        {
            var stored = await dbContext.Set<ControllerTransactionRecord>()
                .AsNoTracking()
                .Where(record => record.ScpId != null && scpIds.Contains(record.ScpId.Value) && serials.Contains(record.TransactionSerial))
                .Select(record => new { record.ScpId, record.TransactionSerial, record.OccurredAtUtc })
                .ToListAsync(cancellationToken);
            existing.UnionWith(stored.Select(record => ((Guid?)record.ScpId, 0, record.TransactionSerial, record.OccurredAtUtc)));
        }

        if (driverNumbers.Count > 0)
        {
            var stored = await dbContext.Set<ControllerTransactionRecord>()
                .AsNoTracking()
                .Where(record => record.ScpId == null && driverNumbers.Contains(record.DriverScpNumber) && serials.Contains(record.TransactionSerial))
                .Select(record => new { record.DriverScpNumber, record.TransactionSerial, record.OccurredAtUtc })
                .ToListAsync(cancellationToken);
            existing.UnionWith(stored.Select(record => ((Guid?)null, record.DriverScpNumber, record.TransactionSerial, record.OccurredAtUtc)));
        }

        return distinct.Where(transaction => !existing.Contains(Key(transaction))).ToList();
    }

    /// <summary>The driver SCP ID only counts for unattributed rows: an accepted controller's ID changes after a 318.</summary>
    private static (Guid?, int, int, DateTimeOffset) Key(ControllerTransactionDto transaction) =>
        (transaction.ScpId, transaction.ScpId is null ? transaction.DriverScpNumber : 0, transaction.TransactionSerial, transaction.OccurredAtUtc);

    private async Task<ControllerActivityRecordResultDto> AddOneByOneAsync(
        IReadOnlyList<ControllerTransactionDto> transactions,
        IReadOnlyList<DriverMessageDto> messages,
        int received,
        CancellationToken cancellationToken)
    {
        dbContext.Set<DriverMessageRecord>().AddRange(messages.Select(ToRecord));
        await dbContext.SaveChangesAsync(cancellationToken);

        var added = 0;
        foreach (var transaction in transactions)
        {
            var record = ToRecord(transaction);
            dbContext.Set<ControllerTransactionRecord>().Add(record);
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                added++;
            }
            catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation })
            {
                dbContext.Entry(record).State = EntityState.Detached;
            }
        }

        return new ControllerActivityRecordResultDto(added, received - added, messages.Count);
    }

    private static ControllerTransactionRecord ToRecord(ControllerTransactionDto transaction) => new()
    {
        ScpId = transaction.ScpId,
        DriverScpNumber = transaction.DriverScpNumber,
        TransactionSerial = transaction.TransactionSerial,
        OccurredAtUtc = transaction.OccurredAtUtc,
        ReceivedAtUtc = transaction.ReceivedAtUtc,
        SourceType = transaction.SourceType,
        SourceNumber = transaction.SourceNumber,
        TransactionType = transaction.TransactionType,
        TransactionTypeName = Cut(transaction.TransactionTypeName, ControllerTransactionRecord.TypeNameMaxLength),
        TransactionCode = transaction.TransactionCode,
        Detail = transaction.Detail,
    };

    public Task<IReadOnlyDictionary<(Guid ScpId, short AcrNumber), AccessPointLabel>> ListAccessPointLabelsAsync(
        IReadOnlyCollection<Guid> scpIds, CancellationToken cancellationToken) =>
        dbContext.LoadAccessPointLabelsAsync(scpIds, cancellationToken);

    private static DriverMessageRecord ToRecord(DriverMessageDto message) => new()
    {
        ScpId = message.ScpId,
        DriverScpNumber = message.DriverScpNumber,
        ReceivedAtUtc = message.ReceivedAtUtc,
        Kind = message.Kind,
        ReplyType = message.ReplyType,
        ReplyTypeName = Cut(message.ReplyTypeName, DriverMessageRecord.ReplyTypeNameMaxLength),
        IsProblem = message.IsProblem,
        Summary = Cut(message.Summary, DriverMessageRecord.SummaryMaxLength)!,
        Detail = message.Detail,
    };

    private static ControllerTransactionDto ToDto(ControllerTransactionRecord record) => new(
        record.ScpId,
        record.DriverScpNumber,
        record.TransactionSerial,
        record.OccurredAtUtc,
        record.ReceivedAtUtc,
        record.SourceType,
        record.SourceNumber,
        record.TransactionType,
        record.TransactionTypeName,
        record.TransactionCode,
        record.Detail);

    private static DriverMessageDto ToDto(DriverMessageRecord record) => new(
        record.ScpId,
        record.DriverScpNumber,
        record.ReceivedAtUtc,
        record.Kind,
        record.ReplyType,
        record.ReplyTypeName,
        record.IsProblem,
        record.Summary,
        record.Detail);

    private static string? Cut(string? value, int maxLength) =>
        value is { Length: > 0 } text && text.Length > maxLength ? text[..(maxLength - 1)] + "…" : value;
}
