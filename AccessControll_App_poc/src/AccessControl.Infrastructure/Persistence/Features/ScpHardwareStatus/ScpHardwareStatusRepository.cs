using AccessControl.Application.Features.ScpHardwareStatus.DTOs;
using AccessControl.Application.Features.ScpHardwareStatus.Ports;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Infrastructure.Persistence.Features.ScpProvisioning;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.ScpHardwareStatus;

internal sealed class ScpHardwareStatusRepository(AccessControlDbContext dbContext) : IScpHardwareStatusRepository
{
    public async Task<IReadOnlyList<HardwareStatusTargetDto>> ListOnlineTargetsAsync(CancellationToken cancellationToken)
    {
        var rows = await dbContext.Set<ScpConnectionStateRecord>()
            .AsNoTracking()
            .Where(state => state.IsOnline && state.SessionScpNumber != null)
            .Join(dbContext.Scps, state => state.ScpId, scp => scp.Id, (state, scp) => new
            {
                scp.Id,
                DriverScpId = state.SessionScpNumber!.Value,
                MaxSio = scp.SioPanels.Max(panel => (short?)panel.Number),
                MaxDoor = scp.Doors.Max(door => (short?)door.Number),
                MaxExitAcr = scp.Doors.Max(door => door.ExitAcrNumber),
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new HardwareStatusTargetDto(
                row.Id,
                row.DriverScpId,
                (row.MaxSio ?? -1) + 1,
                Math.Max(row.MaxDoor ?? -1, row.MaxExitAcr ?? -1) + 1))
            .ToList();
    }

    public Task<Guid?> FindOnlineScpIdAsync(int driverScpId, CancellationToken cancellationToken) =>
        dbContext.Set<ScpConnectionStateRecord>()
            .AsNoTracking()
            .Where(state => state.IsOnline && state.SessionScpNumber == driverScpId)
            .Select(state => (Guid?)state.ScpId)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task UpsertAsync(Guid scpId, IReadOnlyList<HardwareStateDto> rows, CancellationToken cancellationToken)
    {
        var kinds = rows.Select(row => row.Kind).Distinct().ToList();
        var existing = await dbContext.Set<ScpHardwareStateRecord>()
            .Where(state => state.ScpId == scpId && kinds.Contains(state.Kind))
            .ToDictionaryAsync(state => (state.Kind, state.Sio, state.Number), cancellationToken);

        foreach (var row in rows)
        {
            if (!existing.TryGetValue((row.Kind, row.Sio, row.Number), out var record))
            {
                record = new ScpHardwareStateRecord { ScpId = scpId, Kind = row.Kind, Sio = row.Sio, Number = row.Number };
                dbContext.Add(record);
                existing[(row.Kind, row.Sio, row.Number)] = record;
            }

            record.Status = row.Status;
            record.Detail1 = row.Detail1;
            record.Detail2 = row.Detail2;
            record.Detail3 = row.Detail3;
            record.ReportedAtUtc = row.ReportedAtUtc;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
