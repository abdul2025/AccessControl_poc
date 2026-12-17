using AccessControl.Application.Features.ScpProvisioning.DTOs;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Application.Features.ScpProvisioning.Ports;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;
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
                    scp.Allocation.GmtOffsetSeconds,
                    scp.Allocation.PinDigits)))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<PendingScp?> GetPendingBySerialAsync(int serialNumber, CancellationToken cancellationToken) =>
        dbContext.Set<PendingScp>().SingleOrDefaultAsync(pending => pending.SerialNumber == serialNumber, cancellationToken);

    public Task<PendingScp?> GetPendingByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Set<PendingScp>().SingleOrDefaultAsync(pending => pending.Id == id, cancellationToken);

    public void AddPending(PendingScp pending) => dbContext.Set<PendingScp>().Add(pending);

    public void RemovePending(PendingScp pending) => dbContext.Set<PendingScp>().Remove(pending);

    public async Task<IReadOnlyList<PendingIpServerDto>> ListPendingIpServersAsync(CancellationToken cancellationToken) =>
        await dbContext.Set<PendingScp>()
            .AsNoTracking()
            .Where(pending => pending.IsConnecting && pending.IpAddress != null)
            .OrderBy(pending => pending.FirstSeenAtUtc)
            .ThenBy(pending => pending.Id)
            .Select(pending => new PendingIpServerDto(pending.Id, pending.IpAddress!, pending.Port ?? Scp.DefaultPort))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<IpServerTargetDto>> ListIpServerTargetsAsync(CancellationToken cancellationToken) =>
        await dbContext.Scps
            .AsNoTracking()
            .Where(scp => scp.ConnectionMode == ConnectionMode.IpServer && scp.IpAddress != null)
            .OrderBy(scp => scp.ScpNumber)
            .Select(scp => new IpServerTargetDto(
                scp.Id,
                scp.ScpNumber,
                scp.Name,
                scp.IpAddress!,
                scp.Port ?? Scp.DefaultPort,
                new SnapshotAllocation(
                    scp.Allocation.Transactions,
                    scp.Allocation.Cards,
                    scp.Allocation.AccessLevelsPerCard,
                    scp.Allocation.GmtOffsetSeconds,
                    scp.Allocation.PinDigits)))
            .ToListAsync(cancellationToken);

    public Task<IpServerIdentityDto?> GetIpServerIdentityAsync(Guid scpId, CancellationToken cancellationToken) =>
        dbContext.Scps
            .AsNoTracking()
            .Where(scp => scp.Id == scpId && scp.ConnectionMode == ConnectionMode.IpServer)
            .Select(scp => new IpServerIdentityDto(
                new ScpMatchDto(
                    scp.Id,
                    scp.ScpNumber,
                    scp.Name,
                    scp.ConnectionMode,
                    new SnapshotAllocation(
                        scp.Allocation.Transactions,
                        scp.Allocation.Cards,
                        scp.Allocation.AccessLevelsPerCard,
                        scp.Allocation.GmtOffsetSeconds,
                        scp.Allocation.PinDigits)),
                scp.SerialNumber,
                dbContext.Set<ScpConnectionStateRecord>()
                    .Where(state => state.ScpId == scp.Id)
                    .Select(state => state.ReportedSerialNumber)
                    .FirstOrDefault()))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task RecordConnectedAsync(
        Guid scpId,
        int serialNumber,
        ControllerIdentity identity,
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
        record.ReportedSerialNumber = serialNumber;
        record.ClockOffsetSeconds = identity.ClockOffsetSeconds;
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

    public async Task<int> CloseRunningApplyRunsAsync(string reason, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var closed = await dbContext.Set<ScpApplyRunRecord>()
            .Where(run => run.Outcome == ScpApplyOutcome.Running)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(run => run.Outcome, ScpApplyOutcome.Interrupted)
                    .SetProperty(run => run.FinishedAtUtc, nowUtc)
                    .SetProperty(run => run.Reason, reason),
                cancellationToken);

        await dbContext.Set<ScpConnectionStateRecord>()
            .Where(state => state.ApplyState == ScpApplyState.Applying)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(state => state.ApplyState, ScpApplyState.Idle)
                    .SetProperty(state => state.LastError, reason),
                cancellationToken);

        return closed;
    }

    public Task<ApplyTargetDto?> GetApplyTargetAsync(Guid scpId, CancellationToken cancellationToken) =>
        // Joined to Scps so a deleted controller (soft-delete filter) has nothing to apply.
        dbContext.Set<ScpConfigVersion>()
            .AsNoTracking()
            .Where(version => version.ScpId == scpId)
            .Join(dbContext.Scps, version => version.ScpId, scp => scp.Id, (version, scp) => version)
            .OrderByDescending(version => version.Version)
            .Select(version => new ApplyTargetDto(
                version.Id,
                version.Version,
                version.CompiledAtUtc != null,
                version.CompileError,
                dbContext.Set<ScpConnectionStateRecord>()
                    .Where(state => state.ScpId == scpId)
                    .Select(state => state.AppliedVersion)
                    .FirstOrDefault()))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<ApplyInputDto?> GetApplyInputAsync(Guid versionId, CancellationToken cancellationToken)
    {
        var version = await dbContext.Set<ScpConfigVersion>()
            .AsNoTracking()
            .Where(item => item.Id == versionId && item.CompiledAtUtc != null && item.CommandHash != null)
            .Join(dbContext.Scps, item => item.ScpId, scp => scp.Id, (item, scp) => new
            {
                item.Id, item.ScpId, scp.ScpNumber, item.Version, item.CommandHash, item.SnapshotJson,
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (version is null)
        {
            return null;
        }

        // The compiler clears what earlier versions defined (spec §3.7 rule 3a), so recompiling needs them too.
        var earlier = await dbContext.Set<ScpConfigVersion>()
            .AsNoTracking()
            .Where(item => item.ScpId == version.ScpId && item.Version < version.Version)
            .OrderBy(item => item.Version)
            .Select(item => item.SnapshotJson)
            .ToListAsync(cancellationToken);

        return new ApplyInputDto(version.Id, version.ScpNumber, version.Version, version.CommandHash!, version.SnapshotJson, earlier);
    }

    public async Task<Guid> StartApplyRunAsync(Guid scpId, int version, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var run = new ScpApplyRunRecord
        {
            ScpId = scpId,
            Version = version,
            StartedAtUtc = nowUtc,
            Outcome = ScpApplyOutcome.Running,
        };
        dbContext.Set<ScpApplyRunRecord>().Add(run);

        if (await dbContext.Set<ScpConnectionStateRecord>().SingleOrDefaultAsync(state => state.ScpId == scpId, cancellationToken) is { } state)
        {
            state.ApplyState = ScpApplyState.Applying;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();
        return run.Id;
    }

    public async Task AddApplyStepAsync(Guid runId, ApplyStepDto step, CancellationToken cancellationToken)
    {
        dbContext.Set<ScpApplyResultRecord>().Add(new ScpApplyResultRecord
        {
            RunId = runId,
            Order = step.Order,
            CommandNumber = step.CommandNumber,
            Target = Truncate(step.Target, ScpConfigCommandRecord.TargetMaxLength),
            Tag = step.Tag,
            Result = step.Result,
            Detail = step.Detail is null ? null : Truncate(step.Detail, ScpApplyResultRecord.DetailMaxLength),
            AtUtc = step.AtUtc,
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();
    }

    public async Task FinishApplyRunAsync(
        Guid runId,
        ScpApplyOutcome outcome,
        int? failedOrder,
        string? reason,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        var run = await dbContext.Set<ScpApplyRunRecord>().SingleAsync(item => item.Id == runId, cancellationToken);
        run.Outcome = outcome;
        run.FinishedAtUtc = nowUtc;
        run.FailedOrder = failedOrder;
        run.Reason = reason is null ? null : Truncate(reason, ScpApplyRunRecord.ReasonMaxLength);

        if (await dbContext.Set<ScpConnectionStateRecord>().SingleOrDefaultAsync(state => state.ScpId == run.ScpId, cancellationToken) is { } state)
        {
            switch (outcome)
            {
                case ScpApplyOutcome.Succeeded or ScpApplyOutcome.UpToDate:
                    state.AppliedVersion = run.Version;
                    state.ApplyState = ScpApplyState.Idle;
                    state.LastError = null;
                    break;
                case ScpApplyOutcome.Failed:
                    state.ApplyState = ScpApplyState.Failed;
                    state.LastError = reason is null ? null : Truncate(reason, ScpConnectionStateRecord.LastErrorMaxLength);
                    break;
                default:
                    state.ApplyState = ScpApplyState.Idle;
                    state.LastError = reason is null ? null : Truncate(reason, ScpConnectionStateRecord.LastErrorMaxLength);
                    break;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : string.Concat(value.AsSpan(0, maxLength - 1), "…");
}
