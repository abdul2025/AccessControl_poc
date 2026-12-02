using AccessControl.Application.Features.ScpProvisioning.DTOs;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Application.Features.ScpProvisioning.Ports;
using AccessControl.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.ScpProvisioning;

internal sealed class ScpProvisioningRepository(AccessControlDbContext dbContext) : IScpProvisioningRepository
{
    public async Task<IReadOnlyList<UncompiledVersionDto>> ListUncompiledVersionsAsync(
        IReadOnlyCollection<Guid> excludedVersionIds,
        int maxCount,
        CancellationToken cancellationToken)
    {
        // Joined to Scps so versions of deleted controllers (soft-delete filter) are not compiled.
        var batch = await dbContext.Set<ScpConfigVersion>()
            .AsNoTracking()
            .Where(version => version.CompiledAtUtc == null && !excludedVersionIds.Contains(version.Id))
            .Join(dbContext.Scps, version => version.ScpId, scp => scp.Id, (version, scp) => new { version, scp.ScpNumber })
            .OrderBy(item => item.version.PublishedAtUtc)
            .Take(maxCount)
            .Select(item => new { item.version.Id, item.version.ScpId, item.ScpNumber, item.version.Version, item.version.SnapshotJson })
            .ToListAsync(cancellationToken);

        if (batch.Count == 0)
        {
            return [];
        }

        // Every published version of these controllers: the compiler clears what earlier versions defined (spec §3.7 rule 3a).
        var scpIds = batch.Select(item => item.ScpId).Distinct().ToList();
        var history = (await dbContext.Set<ScpConfigVersion>()
                .AsNoTracking()
                .Where(version => scpIds.Contains(version.ScpId))
                .Select(version => new { version.ScpId, version.Version, version.SnapshotJson })
                .ToListAsync(cancellationToken))
            .ToLookup(version => version.ScpId);

        return batch
            .Select(item => new UncompiledVersionDto(
                item.Id,
                item.ScpNumber,
                item.Version,
                item.SnapshotJson,
                history[item.ScpId].Where(version => version.Version < item.Version).OrderBy(version => version.Version)
                    .Select(version => version.SnapshotJson).ToList()))
            .ToList();
    }

    public Task<ScpConfigVersion?> GetVersionForUpdateAsync(Guid versionId, CancellationToken cancellationToken) =>
        dbContext.Set<ScpConfigVersion>().SingleOrDefaultAsync(version => version.Id == versionId, cancellationToken);

    public Task SaveCompiledAsync(ScpConfigVersion version, IReadOnlyList<CompiledCommandDto> commands, CancellationToken cancellationToken)
    {
        dbContext.Set<ScpConfigCommandRecord>().AddRange(commands.Select((command, index) => new ScpConfigCommandRecord
        {
            VersionId = version.Id,
            Order = index + 1,
            Phase = command.Phase,
            CommandNumber = command.CommandNumber,
            Target = Truncate(command.Target, ScpConfigCommandRecord.TargetMaxLength),
            Text = command.Text,
        }));

        // One SaveChanges = one transaction: the version is never marked compiled without its rows.
        return dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task SaveAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);

    public Task<ScpMatchDto?> FindScpBySerialAsync(int serialNumber, CancellationToken cancellationToken) =>
        dbContext.Scps
            .AsNoTracking()
            .Where(scp => scp.SerialNumber == serialNumber)
            .Select(scp => new ScpMatchDto(
                scp.Id,
                scp.ScpNumber,
                scp.Name,
                scp.ConnectionMode,
                new SnapshotAllocation(
                    scp.Allocation.Transactions,
                    scp.Allocation.Cards,
                    scp.Allocation.AccessLevelsPerCard,
                    scp.Allocation.GmtOffsetSeconds)))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<PendingScp?> GetPendingBySerialAsync(int serialNumber, CancellationToken cancellationToken) =>
        dbContext.Set<PendingScp>().SingleOrDefaultAsync(pending => pending.SerialNumber == serialNumber, cancellationToken);

    public void AddPending(PendingScp pending) => dbContext.Set<PendingScp>().Add(pending);

    public async Task RecordConnectedAsync(
        Guid scpId,
        ControllerIdentity identity,
        double clockOffsetSeconds,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        var states = dbContext.Set<ScpConnectionStateRecord>();

        // A driver ID belongs to one session at a time: a controller that took over this ID is no longer that one.
        await states
            .Where(state => state.SessionScpNumber == identity.DriverScpId && state.ScpId != scpId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.IsOnline, false), cancellationToken);

        var record = await states.SingleOrDefaultAsync(state => state.ScpId == scpId, cancellationToken);
        if (record is null)
        {
            record = new ScpConnectionStateRecord { ScpId = scpId };
            states.Add(record);
        }

        record.IsOnline = true;
        record.SessionScpNumber = identity.DriverScpId;
        record.LastSeenAtUtc = nowUtc;
        record.LastIdReportAtUtc = nowUtc;
        record.FirmwareVersion = Truncate(identity.FirmwareVersion, ScpConnectionStateRecord.FirmwareMaxLength);
        record.MacAddress = Truncate(identity.MacAddress, ScpConnectionStateRecord.MacMaxLength);
        record.ReportedScpId = identity.ReportedScpId;
        record.ClockOffsetSeconds = clockOffsetSeconds;
        record.MatchedAtUtc ??= nowUtc;  // first match locks the serial (spec §3.7 rule 4)

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> RecordOfflineAsync(int driverScpId, DateTimeOffset nowUtc, CancellationToken cancellationToken) =>
        await dbContext.Set<ScpConnectionStateRecord>()
            .Where(state => state.SessionScpNumber == driverScpId && state.IsOnline)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(state => state.IsOnline, false)
                    .SetProperty(state => state.LastSeenAtUtc, nowUtc),
                cancellationToken) > 0;

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : string.Concat(value.AsSpan(0, maxLength - 1), "…");
}
