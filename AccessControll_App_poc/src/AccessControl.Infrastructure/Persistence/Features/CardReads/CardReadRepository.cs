using AccessControl.Application.Features.CardReads.DTOs;
using AccessControl.Application.Features.CardReads.Ports;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.ControllerCommands;
using AccessControl.Infrastructure.Persistence.Features.ScpProvisioning;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.CardReads;

internal sealed class CardReadRepository(AccessControlDbContext dbContext) : ICardReadRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public Task<Guid?> FindOnlineScpIdAsync(int driverScpId, CancellationToken cancellationToken) =>
        dbContext.Set<ScpConnectionStateRecord>()
            .AsNoTracking()
            .Where(state => state.IsOnline && state.SessionScpNumber == driverScpId)
            .Select(state => (Guid?)state.ScpId)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task AddIfNewAsync(Guid scpId, CardReadDto read, CancellationToken cancellationToken)
    {
        var reads = dbContext.Set<CardReadRecord>();
        if (await reads.AnyAsync(
                record => record.ScpId == scpId && record.TransactionSerial == read.TransactionSerial && record.OccurredAtUtc == read.OccurredAtUtc,
                cancellationToken))
        {
            return;
        }

        var record = new CardReadRecord
        {
            ScpId = scpId,
            TransactionSerial = read.TransactionSerial,
            OccurredAtUtc = read.OccurredAtUtc,
            ReceivedAtUtc = read.ReceivedAtUtc,
            AcrNumber = read.AcrNumber,
            TransactionType = read.TransactionType,
            TransactionCode = read.TransactionCode,
            BitCount = read.BitCount,
            RawBits = read.RawBits,
            FormatNumber = read.FormatNumber,
            FacilityCode = read.FacilityCode,
            CardNumber = read.CardNumber,
            IssueCode = read.IssueCode,
        };
        reads.Add(record);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation })
        {
            // The same read stored by a concurrent save: nothing to do.
            dbContext.Entry(record).State = EntityState.Detached;
        }
    }

    public async Task<IReadOnlyList<StoredCardReadDto>> ListRecentAsync(Guid? scpId, int take, CancellationToken cancellationToken)
    {
        var rows = await dbContext.Set<CardReadRecord>()
            .AsNoTracking()
            .Where(read => scpId == null || read.ScpId == scpId)
            .OrderByDescending(read => read.Id)
            .Take(take)
            .Join(dbContext.Scps, read => read.ScpId, scp => scp.Id, (read, scp) => new { Read = read, scp.Name, scp.ScpNumber })
            .OrderByDescending(row => row.Read.Id)
            .ToListAsync(cancellationToken);

        // The access point each ACR number belongs to now (entry ACR = door number, exit ACR = paired number).
        var scpIds = rows.Select(row => row.Read.ScpId).Distinct().ToList();
        var doors = await dbContext.Scps
            .AsNoTracking()
            .Where(scp => scpIds.Contains(scp.Id))
            .SelectMany(scp => scp.Doors.Select(door => new { ScpId = scp.Id, door.Number, door.ExitAcrNumber, door.Name }))
            .ToListAsync(cancellationToken);
        var accessPoints = doors
            .Select(door => (Key: (door.ScpId, door.Number), door.Name))
            .Concat(doors.Where(door => door.ExitAcrNumber is not null)
                .Select(door => (Key: (door.ScpId, door.ExitAcrNumber!.Value), Name: $"{door.Name} (exit reader)")))
            .ToDictionary(pair => pair.Key, pair => pair.Name);

        return rows
            .Select(row => new StoredCardReadDto(
                row.Read.Id,
                row.Read.ScpId,
                row.Name,
                row.ScpNumber,
                accessPoints.GetValueOrDefault((row.Read.ScpId, row.Read.AcrNumber)),
                new CardReadDto(
                    row.Read.TransactionSerial,
                    row.Read.OccurredAtUtc,
                    row.Read.ReceivedAtUtc,
                    row.Read.AcrNumber,
                    row.Read.TransactionType,
                    row.Read.TransactionCode,
                    row.Read.BitCount,
                    row.Read.RawBits,
                    row.Read.FormatNumber,
                    row.Read.FacilityCode,
                    row.Read.CardNumber,
                    row.Read.IssueCode)))
            .ToList();
    }

    public async Task<IReadOnlyList<SentSimulatedReadDto>> ListSimulatedReadsAsync(
        IReadOnlyCollection<Guid> scpIds,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken)
    {
        var commands = await dbContext.Set<ControllerCommand>()
            .AsNoTracking()
            .Where(command => scpIds.Contains(command.ScpId)
                && (command.Kind == ControllerCommandKind.SimulateCardReadRaw || command.Kind == ControllerCommandKind.SimulateCardRead)
                && command.Status == ControllerCommandStatus.Succeeded
                && command.SentAtUtc >= sinceUtc)
            .ToListAsync(cancellationToken);

        return commands
            .Where(command => command.SimulatedCard is not null && command.SentAtUtc is not null)
            .Select(command => new SentSimulatedReadDto(command.ScpId, command.AcrNumber, command.SentAtUtc!.Value, command.SimulatedCard!))
            .ToList();
    }

    public async Task<IReadOnlyList<CardReadScpOptionDto>> ListScpOptionsAsync(CancellationToken cancellationToken) =>
        await dbContext.Scps
            .AsNoTracking()
            .OrderBy(scp => scp.ScpNumber)
            .Select(scp => new CardReadScpOptionDto(scp.Id, scp.Name, scp.ScpNumber))
            .ToListAsync(cancellationToken);
}
