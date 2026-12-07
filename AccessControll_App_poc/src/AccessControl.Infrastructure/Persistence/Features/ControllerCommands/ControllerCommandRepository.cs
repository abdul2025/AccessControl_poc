using AccessControl.Application.Features.ControllerCommands.DTOs;
using AccessControl.Application.Features.ControllerCommands.Ports;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.ControllerCommands;
using AccessControl.Infrastructure.Persistence.Features.ScpProvisioning;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.ControllerCommands;

internal sealed class ControllerCommandRepository(AccessControlDbContext dbContext) : IControllerCommandRepository
{
    public async Task<ReaderLinkTargetDto?> FindReaderLinkTargetAsync(Guid scpId, Guid readerId, CancellationToken cancellationToken)
    {
        var reader = await dbContext.Scps
            .AsNoTracking()
            .Where(scp => scp.Id == scpId)
            .SelectMany(scp => scp.Readers.Where(item => item.Id == readerId), (scp, item) => new
            {
                item.Name,
                item.Interface,
                item.SecureChannel,
                scp.PublishedVersion,
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (reader is null)
        {
            return null;
        }

        var door = await dbContext.Scps
            .AsNoTracking()
            .Where(scp => scp.Id == scpId)
            .SelectMany(scp => scp.Doors)
            .Where(item => item.EntryReaderId == readerId || item.ExitReaderId == readerId)
            .Select(item => new { item.Number, item.EntryReaderId, item.ExitAcrNumber })
            .SingleOrDefaultAsync(cancellationToken);

        short? acrNumber = door is null ? null : door.EntryReaderId == readerId ? door.Number : door.ExitAcrNumber;
        return new ReaderLinkTargetDto(reader.Name, reader.Interface, reader.SecureChannel, acrNumber, reader.PublishedVersion);
    }

    public async Task<SimulationTargetDto?> FindSimulationTargetAsync(Guid scpId, CancellationToken cancellationToken)
    {
        var scp = await dbContext.Scps
            .AsNoTracking()
            .Where(item => item.Id == scpId)
            .Select(item => new { item.Name, item.ScpNumber })
            .SingleOrDefaultAsync(cancellationToken);
        if (scp is null)
        {
            return null;
        }

        // Online = accepted on this connection, as for dispatching (ListPendingAsync).
        var state = await dbContext.Set<ScpConnectionStateRecord>()
            .AsNoTracking()
            .Where(item => item.ScpId == scpId)
            .Select(item => new { IsOnline = item.IsOnline && item.SessionScpNumber != null, item.AppliedVersion })
            .SingleOrDefaultAsync(cancellationToken);

        var snapshotJson = state?.AppliedVersion is { } applied
            ? await dbContext.Set<ScpConfigVersion>()
                .AsNoTracking()
                .Where(version => version.ScpId == scpId && version.Version == applied)
                .Select(version => version.SnapshotJson)
                .SingleOrDefaultAsync(cancellationToken)
            : null;

        return new SimulationTargetDto(scp.Name, scp.ScpNumber, state?.IsOnline ?? false, state?.AppliedVersion, snapshotJson);
    }

    public Task<bool> HasOpenCommandAsync(Guid scpId, short acrNumber, CancellationToken cancellationToken) =>
        Commands.AnyAsync(
            command => command.ScpId == scpId && command.AcrNumber == acrNumber
                && (command.Status == ControllerCommandStatus.Pending || command.Status == ControllerCommandStatus.Sent),
            cancellationToken);

    public async Task<IReadOnlyList<ControllerCommandDto>> ListRecentAsync(
        Guid scpId,
        IReadOnlyCollection<ControllerCommandKind> kinds,
        int maxCount,
        CancellationToken cancellationToken)
    {
        var rows = await Commands
            .AsNoTracking()
            .Where(command => command.ScpId == scpId && kinds.Contains(command.Kind))
            .OrderByDescending(command => command.RequestedAtUtc)
            .Take(maxCount)
            .ToListAsync(cancellationToken);

        return rows
            .Select(command => new ControllerCommandDto(
                command.Id,
                command.Kind,
                command.AcrNumber,
                command.TargetName,
                command.Status,
                command.RequestedAtUtc,
                command.RequestedBy,
                command.CompletedAtUtc,
                command.FailureReason,
                command.SimulatedCard))
            .ToList();
    }

    public async Task<IReadOnlyList<(ControllerCommand Command, int? DriverScpId)>> ListPendingAsync(CancellationToken cancellationToken)
    {
        var pending = await Commands
            .Where(command => command.Status == ControllerCommandStatus.Pending)
            .OrderBy(command => command.RequestedAtUtc)
            .ToListAsync(cancellationToken);
        if (pending.Count == 0)
        {
            return [];
        }

        // Online = accepted on this connection (IsOnline is set after 1107 / 1105 were posted), like the status poll.
        var scpIds = pending.Select(command => command.ScpId).Distinct().ToList();
        var online = await dbContext.Set<ScpConnectionStateRecord>()
            .AsNoTracking()
            .Where(state => scpIds.Contains(state.ScpId) && state.IsOnline && state.SessionScpNumber != null)
            .ToDictionaryAsync(state => state.ScpId, state => state.SessionScpNumber!.Value, cancellationToken);

        return pending
            .Select(command => (command, online.TryGetValue(command.ScpId, out var driverScpId) ? (int?)driverScpId : null))
            .ToList();
    }

    public Task<ControllerCommand?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        Commands.SingleOrDefaultAsync(command => command.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ControllerCommand>> ListSentAsync(int? driverScpId, CancellationToken cancellationToken) =>
        await Commands
            .Where(command => command.Status == ControllerCommandStatus.Sent
                && (driverScpId == null || command.SessionScpNumber == driverScpId))
            .ToListAsync(cancellationToken);

    public Task<ControllerCommand?> FindSentAsync(int driverScpId, int driverTag, CancellationToken cancellationToken) =>
        Commands
            .Where(command => command.Status == ControllerCommandStatus.Sent
                && command.SessionScpNumber == driverScpId && command.DriverTag == driverTag)
            .OrderByDescending(command => command.SentAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public void Add(ControllerCommand command) => Commands.Add(command);

    public Task SaveAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);

    private DbSet<ControllerCommand> Commands => dbContext.Set<ControllerCommand>();
}
