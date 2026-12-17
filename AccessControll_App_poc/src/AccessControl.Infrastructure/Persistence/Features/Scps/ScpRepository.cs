using AccessControl.Application.Common.Paging;
using AccessControl.Application.Features.Locations;
using AccessControl.Application.Features.Scps;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Application.Features.Scps.Ports;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;
using AccessControl.Infrastructure.Persistence.Features.Locations;
using AccessControl.Infrastructure.Persistence.Features.ScpHardwareStatus;
using AccessControl.Infrastructure.Persistence.Features.ScpProvisioning;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.Scps;

internal sealed class ScpRepository(AccessControlDbContext dbContext) : IScpRepository
{
    public const int MaxSiteOptions = 1000;
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public async Task<PagedResponse<ScpListItemDto>> ListAsync(
        ScpListFilter filter,
        PagedRequest request,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Scps.AsNoTracking();

        if (filter.SiteId is { } siteId)
        {
            query = query.Where(scp => scp.SiteId == siteId);
        }

        if (filter.Search is { } search)
        {
            // EF Core escapes LIKE wildcards in the term; the column collation makes it case-insensitive.
            query = query.Where(scp => scp.Name.Contains(search)
                || (scp.IpAddress != null && scp.IpAddress.Contains(search)));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var states = dbContext.Set<ScpConnectionStateRecord>();
        var rows = await query
            .Join(dbContext.Locations, scp => scp.SiteId, site => site.Id, (scp, site) => new { scp, site })
            .OrderBy(row => row.scp.ScpNumber)
            .ThenBy(row => row.scp.Id)
            .Skip(request.Skip)
            .Take(request.PageSize)
            .Select(row => new
            {
                row.scp.Id,
                row.scp.Name,
                row.scp.ScpNumber,
                SiteCode = row.site.Code,
                OrganizationCode = dbContext.Organizations.Where(organization => organization.Id == row.site.OrganizationId).Select(organization => organization.Code).First(),
                CityName = dbContext.Cities.Where(city => city.Id == row.site.CityId).Select(city => city.Name).FirstOrDefault(),
                row.scp.ConnectionMode,
                row.scp.SerialNumber,
                row.scp.IpAddress,
                row.scp.PublishedVersion,
                AppliedVersion = states.Where(state => state.ScpId == row.scp.Id).Select(state => state.AppliedVersion).FirstOrDefault(),
                ApplyState = states.Where(state => state.ScpId == row.scp.Id).Select(state => (ScpApplyState?)state.ApplyState).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row => new ScpListItemDto(
                row.Id,
                row.Name,
                row.ScpNumber,
                SitePath.Format(row.OrganizationCode, row.CityName, row.SiteCode),
                row.ConnectionMode,
                row.SerialNumber,
                row.IpAddress,
                ScpSyncStatuses.Derive(row.PublishedVersion, row.AppliedVersion, row.ApplyState)))
            .ToList();

        return new PagedResponse<ScpListItemDto>(items, request.Page, request.PageSize, totalCount);
    }

    public async Task<ScpDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await dbContext.Scps
            .AsNoTracking()
            .Where(scp => scp.Id == id)
            .Join(dbContext.Locations, scp => scp.SiteId, site => site.Id, (scp, site) => new
            {
                Scp = scp,
                SiteCode = site.Code,
                OrganizationCode = dbContext.Organizations.Where(organization => organization.Id == site.OrganizationId).Select(organization => organization.Code).First(),
                CityName = dbContext.Cities.Where(city => city.Id == site.CityId).Select(city => city.Name).FirstOrDefault(),
                SiteName = site.Name,
                Panels = scp.SioPanels
                    .OrderBy(panel => panel.Number)
                    .Select(panel => new
                    {
                        panel.Id,
                        panel.Number,
                        panel.Model,
                        panel.Port,
                        panel.Address,
                        panel.Name,
                        panel.InstalledInId,
                        Inputs = panel.Inputs
                            .OrderBy(point => point.Number)
                            .Select(point => new InputPointDto(
                                point.Id, point.Number, point.Name, point.Contact, point.Supervised, point.Monitored, point.Dedicated))
                            .ToList(),
                        Outputs = panel.Outputs
                            .OrderBy(point => point.Number)
                            .Select(point => new OutputPointDto(point.Id, point.Number, point.Name, point.PulseSeconds))
                            .ToList(),
                    })
                    .ToList(),
                Readers = scp.Readers
                    .Select(reader => new
                    {
                        reader.Id,
                        reader.SioPanelId,
                        reader.Number,
                        reader.Name,
                        reader.Model,
                        reader.Interface,
                        reader.OsdpAddress,
                        reader.OsdpBaudRate,
                        reader.SecureChannel,
                        reader.HasKeypad,
                        reader.Description,
                    })
                    .ToList(),
                Doors = scp.Doors.OrderBy(door => door.Number).ToList(),
                RowVersion = EF.Property<byte[]>(scp, AccessControlDbContext.RowVersionPropertyName),
            })
            .AsSplitQuery()
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var scp = row.Scp;
        var locations = await dbContext.LoadTreeAsync([scp.SiteId], cancellationToken);
        string? LocationLabel(Guid? locationId) => locationId is { } value ? locations.LabelOf(value) : null;

        // Reader capacity comes from the model catalog, which lives in code, so it is added after the query.
        var panels = row.Panels
            .Select(panel => new SioPanelDto(
                panel.Id,
                panel.Number,
                panel.Model,
                panel.Port,
                panel.Address,
                panel.Name,
                panel.InstalledInId,
                LocationLabel(panel.InstalledInId),
                HardwareCatalog.For(panel.Model).ReaderPorts,
                panel.Inputs,
                panel.Outputs))
            .ToList();

        // Display names for readers and door points are resolved in memory from the rows already loaded.
        var sioNumbers = panels.ToDictionary(panel => panel.Id, panel => panel.Number);
        var readers = row.Readers
            .Select(reader => new ReaderDto(
                reader.Id,
                reader.SioPanelId,
                sioNumbers.GetValueOrDefault(reader.SioPanelId),
                reader.Number,
                reader.Name,
                reader.Model,
                reader.Interface,
                reader.OsdpAddress,
                reader.OsdpBaudRate,
                reader.SecureChannel,
                reader.HasKeypad,
                reader.Description))
            .OrderBy(reader => reader.SioNumber)
            .ThenBy(reader => reader.Number)
            .ToList();

        var readerNames = readers.ToDictionary(reader => reader.Id, reader => reader.Name);
        var inputNames = panels.SelectMany(panel => panel.Inputs.Select(point => (point.Id, Name: $"SIO {panel.Number} · {point.Name}")))
            .ToDictionary(pair => pair.Id, pair => pair.Name);
        var outputNames = panels.SelectMany(panel => panel.Outputs.Select(point => (point.Id, Name: $"SIO {panel.Number} · {point.Name}")))
            .ToDictionary(pair => pair.Id, pair => pair.Name);

        string? NameOf(Dictionary<Guid, string> names, Guid? id) => id is { } value ? names.GetValueOrDefault(value) : null;

        var doors = row.Doors
            .Select(door => new DoorDto(
                door.Id,
                door.Number,
                door.Name,
                door.EntryReaderId,
                readerNames.GetValueOrDefault(door.EntryReaderId) ?? "?",
                door.ExitReaderId,
                NameOf(readerNames, door.ExitReaderId),
                door.ExitAcrNumber,
                door.LockOutputId,
                outputNames.GetValueOrDefault(door.LockOutputId) ?? "?",
                door.DoorContactInputId,
                NameOf(inputNames, door.DoorContactInputId),
                door.ExitButtonInputId,
                NameOf(inputNames, door.ExitButtonInputId),
                door.StrikeMinSeconds,
                door.StrikeMaxSeconds,
                door.HeldOpenSeconds,
                door.AccessMode,
                door.ExitAccessMode,
                door.Type,
                door.LeadsToId,
                locations.LabelOf(door.LeadsToId),
                door.FromId,
                LocationLabel(door.FromId),
                AccessPointCodes.Format(row.OrganizationCode, locations.CodesOf(door.LeadsToId), door.LeadsToOrder ?? 1),
                door.Purpose,
                door.ExitMeaning,
                door.CountsForAttendance))
            .ToList();

        var latestVersion = await GetLatestVersionAsync(id, cancellationToken);
        var connection = await dbContext.Set<ScpConnectionStateRecord>()
            .AsNoTracking()
            .Where(state => state.ScpId == id)
            .Select(state => new ScpConnectionDto(
                state.IsOnline,
                state.LastSeenAtUtc,
                state.FirmwareVersion,
                state.MacAddress,
                state.ReportedScpId,
                state.ReportedSerialNumber,
                state.AppliedVersion,
                state.ApplyState,
                state.LastError))
            .SingleOrDefaultAsync(cancellationToken);
        var latestRun = await GetLatestApplyRunAsync(id, cancellationToken);

        return new ScpDto(
            scp.Id,
            scp.SiteId,
            SitePath.Format(row.OrganizationCode, row.CityName, row.SiteCode),
            row.SiteName,
            scp.InstalledInId,
            LocationLabel(scp.InstalledInId),
            scp.Name,
            scp.ScpNumber,
            scp.Model,
            scp.ConnectionMode,
            scp.SerialNumber,
            scp.IpAddress,
            scp.Port,
            scp.Description,
            new ScpAllocationDto(
                scp.Allocation.Transactions,
                scp.Allocation.Cards,
                scp.Allocation.AccessLevelsPerCard,
                scp.Allocation.GmtOffsetSeconds,
                scp.Allocation.PinDigits),
            ScpSyncStatuses.Derive(scp.PublishedVersion, connection?.AppliedVersion, connection?.ApplyState),
            scp.PublishedVersion,
            connection?.AppliedVersion,
            scp.CanChangeScpNumber,
            IsIdentityLocked: false,         // decided by the service (IsIdentityLockedAsync)
            HasUnpublishedChanges: false,   // decided by the service, which compares the draft with the snapshot
            latestVersion,
            connection,
            latestRun,
            panels,
            Scp.NextFreeSioNumber(panels.Select(panel => panel.Number)),
            readers,
            doors,
            Scp.NextFreeDoorNumber(row.Doors.SelectMany(door => door.ExitAcrNumber is { } exitAcr ? [door.Number, exitAcr] : new[] { door.Number })),
            scp.CreatedAtUtc,
            scp.CreatedBy,
            scp.UpdatedAtUtc,
            scp.UpdatedBy,
            row.RowVersion);
    }

    /// <summary>Loads the whole aggregate; split queries avoid multiplying rows across SIOs × inputs × outputs.</summary>
    public Task<Scp?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Scps
            .Include(scp => scp.SioPanels).ThenInclude(panel => panel.Inputs)
            .Include(scp => scp.SioPanels).ThenInclude(panel => panel.Outputs)
            .Include(scp => scp.Readers)
            .Include(scp => scp.Doors)
            .AsSplitQuery()
            .SingleOrDefaultAsync(scp => scp.Id == id, cancellationToken);

    public Task<Scp?> GetAggregateForReadAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Scps
            .AsNoTracking()
            .Include(scp => scp.SioPanels).ThenInclude(panel => panel.Inputs)
            .Include(scp => scp.SioPanels).ThenInclude(panel => panel.Outputs)
            .Include(scp => scp.Readers)
            .Include(scp => scp.Doors)
            .AsSplitQuery()
            .SingleOrDefaultAsync(scp => scp.Id == id, cancellationToken);

    public Task<Result> PublishAsync(Scp scp, ScpConfigVersion version, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(scp, expectedRowVersion);
        dbContext.Entry(scp).State = EntityState.Modified;
        dbContext.Add(version);
        return SaveAsync(cancellationToken);
    }

    public async Task<ScpCommandListDto?> GetCommandsAsync(Guid scpId, int? version, CancellationToken cancellationToken)
    {
        var scp = await dbContext.Scps
            .AsNoTracking()
            .Where(item => item.Id == scpId)
            .Select(item => new { item.ScpNumber, item.Name })
            .SingleOrDefaultAsync(cancellationToken);
        if (scp is null)
        {
            return null;
        }

        var versions = dbContext.Set<ScpConfigVersion>().AsNoTracking().Where(item => item.ScpId == scpId);
        var selected = await versions
            .Where(item => version == null || item.Version == version)
            .OrderByDescending(item => item.Version)
            .Select(item => new { item.Id, item.Version, item.PublishedAtUtc, item.PublishedBy, item.CompiledAtUtc, item.CompileError })
            .FirstOrDefaultAsync(cancellationToken);
        if (selected is null)
        {
            return null;
        }

        var allVersions = await versions
            .OrderByDescending(item => item.Version)
            .Select(item => item.Version)
            .ToListAsync(cancellationToken);
        var commands = await dbContext.Set<ScpConfigCommandRecord>()
            .AsNoTracking()
            .Where(command => command.VersionId == selected.Id)
            .OrderBy(command => command.Order)
            .Select(command => new ScpCompiledCommandDto(command.Order, command.Phase, command.CommandNumber, command.Target, command.Text))
            .ToListAsync(cancellationToken);

        return new ScpCommandListDto(
            scpId,
            scp.ScpNumber,
            scp.Name,
            selected.Version,
            selected.PublishedAtUtc,
            selected.PublishedBy,
            selected.CompiledAtUtc,
            selected.CompileError,
            allVersions,
            commands);
    }

    private Task<ScpVersionSummaryDto?> GetLatestVersionAsync(Guid scpId, CancellationToken cancellationToken) =>
        dbContext.Set<ScpConfigVersion>()
            .AsNoTracking()
            .Where(version => version.ScpId == scpId)
            .OrderByDescending(version => version.Version)
            .Select(version => new ScpVersionSummaryDto(
                version.Version,
                version.PublishedAtUtc,
                version.PublishedBy,
                version.SnapshotHash,
                version.CompiledAtUtc,
                version.CompileError,
                // The version's own commands; connection / check / finish rows are context, not configuration.
                dbContext.Set<ScpConfigCommandRecord>().Count(command =>
                    command.VersionId == version.Id && command.Phase == ScpCommandPhase.Configuration)))
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<ScpApplyRunDto?> GetLatestApplyRunAsync(Guid scpId, CancellationToken cancellationToken)
    {
        var run = await dbContext.Set<ScpApplyRunRecord>()
            .AsNoTracking()
            .Where(item => item.ScpId == scpId)
            .OrderByDescending(item => item.StartedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (run is null)
        {
            return null;
        }

        var results = await dbContext.Set<ScpApplyResultRecord>()
            .AsNoTracking()
            .Where(result => result.RunId == run.Id)
            .OrderBy(result => result.Order)
            .Select(result => new ScpApplyResultDto(result.Order, result.CommandNumber, result.Target, result.Result, result.Detail, result.AtUtc))
            .ToListAsync(cancellationToken);

        return new ScpApplyRunDto(run.Version, run.StartedAtUtc, run.FinishedAtUtc, run.Outcome, run.Reason, results);
    }

    public Task<string?> GetLatestSnapshotJsonAsync(Guid scpId, CancellationToken cancellationToken) =>
        dbContext.Set<ScpConfigVersion>()
            .AsNoTracking()
            .Where(version => version.ScpId == scpId)
            .OrderByDescending(version => version.Version)
            .Select(version => version.SnapshotJson)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<CardFormat>> ListCardFormatsAsync(CancellationToken cancellationToken) =>
        await dbContext.Set<CardFormat>().AsNoTracking().OrderBy(format => format.Number).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<HardwareStateDto>> ListHardwareStatesAsync(Guid scpId, CancellationToken cancellationToken) =>
        await dbContext.Set<ScpHardwareStateRecord>()
            .AsNoTracking()
            .Where(state => state.ScpId == scpId)
            .Select(state => new HardwareStateDto(
                state.Kind, state.Sio, state.Number, state.Status, state.Detail1, state.Detail2, state.Detail3, state.ReportedAtUtc))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SiteOptionDto>> ListSiteOptionsAsync(CancellationToken cancellationToken) =>
        await dbContext.Sites()
            .AsNoTracking()
            .Join(dbContext.Organizations, site => site.OrganizationId, organization => organization.Id, (site, organization) => new
            {
                site,
                organization.Code,
                CityName = dbContext.Cities.Where(city => city.Id == site.CityId).Select(city => city.Name).FirstOrDefault(),
            })
            .OrderBy(row => row.Code)
            .ThenBy(row => row.CityName)
            .ThenBy(row => row.site.Code)
            .ThenBy(row => row.site.Id)
            .Take(MaxSiteOptions)
            .Select(row => new SiteOptionDto(row.site.Id, row.Code, row.CityName, row.site.Code, row.site.Name))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<InstalledInOptionDto>> ListInstalledInOptionsAsync(CancellationToken cancellationToken)
    {
        var locations = await dbContext.Locations
            .AsNoTracking()
            .Where(location => location.SiteId != null)
            .Select(location => new { location.Id, SiteId = location.SiteId!.Value, location.Name })
            .ToListAsync(cancellationToken);
        var tree = await dbContext.LoadTreeAsync(locations.Select(location => location.SiteId).Distinct().ToList(), cancellationToken);

        return locations
            .OrderBy(location => tree.PathOf(location.Id), StringComparer.Ordinal)   // by path: a location before what is inside it
            .Select(location => new InstalledInOptionDto(location.Id, location.SiteId, tree.LabelOf(location.Id)))
            .ToList();
    }

    public async Task<IReadOnlyList<ScpLocationOptionDto>> ListLocationOptionsAsync(Guid siteId, CancellationToken cancellationToken)
    {
        var organizationCode = await dbContext.Sites()
            .AsNoTracking()
            .Where(site => site.Id == siteId)
            .Join(dbContext.Organizations, site => site.OrganizationId, organization => organization.Id, (_, organization) => organization.Code)
            .SingleOrDefaultAsync(cancellationToken);
        if (organizationCode is null)
        {
            return [];
        }

        var tree = await dbContext.LoadTreeAsync([siteId], cancellationToken);
        var usedOrders = (await dbContext.Scps
                .AsNoTracking()
                .Where(scp => scp.SiteId == siteId)
                .SelectMany(scp => scp.Doors)
                .Where(door => door.LeadsToOrder != null)
                .Select(door => new { door.LeadsToId, Order = door.LeadsToOrder!.Value })
                .ToListAsync(cancellationToken))
            .ToLookup(door => door.LeadsToId, door => door.Order);

        return tree.Nodes
            .OrderBy(node => tree.PathOf(node.Id), StringComparer.Ordinal)   // by path: a location before what is inside it
            .Select(node =>
            {
                var order = AccessPointCodes.NextOrder(usedOrders[node.Id], tree.DirectlyInside(node.Id).Select(inside => inside.Code));
                return new ScpLocationOptionDto(
                    node.Id,
                    node.Id == siteId,
                    tree.LabelOf(node.Id),
                    order,
                    AccessPointCodes.Format(organizationCode, tree.CodesOf(node.Id), order));
            })
            .ToList();
    }

    public Task<bool> SiteExistsAsync(Guid siteId, CancellationToken cancellationToken) =>
        dbContext.Sites().AsNoTracking().AnyAsync(site => site.Id == siteId, cancellationToken);

    public Task<bool> IsLocationInSiteAsync(Guid locationId, Guid siteId, CancellationToken cancellationToken) =>
        dbContext.Locations.AsNoTracking().AnyAsync(location => location.Id == locationId && location.SiteId == siteId, cancellationToken);

    public Task<bool> ScpNumberExistsAsync(short scpNumber, Guid? excludeId, CancellationToken cancellationToken) =>
        dbContext.Scps
            .AsNoTracking()
            .AnyAsync(scp => scp.ScpNumber == scpNumber && (excludeId == null || scp.Id != excludeId), cancellationToken);

    public Task<bool> SerialNumberExistsAsync(int serialNumber, Guid? excludeId, CancellationToken cancellationToken) =>
        dbContext.Scps
            .AsNoTracking()
            .AnyAsync(scp => scp.SerialNumber == serialNumber && (excludeId == null || scp.Id != excludeId), cancellationToken);

    public async Task<bool> IsIdentityLockedAsync(Guid scpId, int? serialNumber, CancellationToken cancellationToken) =>
        await dbContext.Set<ScpConnectionStateRecord>()
            .AsNoTracking()
            .AnyAsync(state => state.ScpId == scpId && state.MatchedAtUtc != null, cancellationToken)
        || (serialNumber is { } serial
            && await dbContext.Set<PendingScp>().AsNoTracking().AnyAsync(pending => pending.SerialNumber == serial, cancellationToken));

    // Same "available" rule as the Available controllers list (PendingScpRepository), and identified: pending and on no record.
    public Task<PendingScpIdentityDto?> GetAvailablePendingAsync(Guid pendingScpId, CancellationToken cancellationToken) =>
        dbContext.Set<PendingScp>()
            .AsNoTracking()
            .Where(pending => pending.Id == pendingScpId
                && pending.Status == PendingScpStatus.Pending
                && pending.SerialNumber != null
                && !pending.IsConnecting
                && !dbContext.Scps.Any(scp => scp.SerialNumber == pending.SerialNumber))
            .Select(pending => new PendingScpIdentityDto(pending.SerialNumber!.Value, pending.ConnectionMode, pending.IpAddress, pending.Port))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> NameExistsInSiteAsync(Guid siteId, string name, Guid? excludeId, CancellationToken cancellationToken) =>
        dbContext.Scps
            .AsNoTracking()
            .AnyAsync(scp => scp.SiteId == siteId && scp.Name == name && (excludeId == null || scp.Id != excludeId), cancellationToken);

    public async Task<short?> GetNextFreeScpNumberAsync(CancellationToken cancellationToken)
    {
        var used = await dbContext.Scps
            .AsNoTracking()
            .OrderBy(scp => scp.ScpNumber)
            .Select(scp => scp.ScpNumber)
            .ToListAsync(cancellationToken);

        var candidate = Scp.MinScpNumber;
        foreach (var number in used)
        {
            if (number > candidate)
            {
                break;
            }

            if (number == candidate)
            {
                candidate++;
            }
        }

        return candidate <= Scp.MaxScpNumber ? candidate : null;
    }

    public Task<Result> AddAsync(Scp scp, CancellationToken cancellationToken)
    {
        dbContext.Scps.Add(scp);
        return SaveAsync(cancellationToken);
    }

    public Task<Result> UpdateAsync(Scp scp, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(scp, expectedRowVersion);

        // Child changes do not touch the root's columns, so EF would not check (or bump) its row version.
        // Marking the root modified makes every change concurrency-checked against the version the caller read.
        dbContext.Entry(scp).State = EntityState.Modified;
        return SaveAsync(cancellationToken);
    }

    public Task<Result> DeleteAsync(Scp scp, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(scp, expectedRowVersion);
        dbContext.Scps.Remove(scp);   // the interceptor turns the controller into a soft delete

        // Removing the root cascades "Deleted" to its loaded children immediately. The controller is only
        // soft-deleted, so its hardware layout rows stay as they are (history and a possible restore keep them).
        foreach (var child in dbContext.ChangeTracker.Entries()
                     .Where(entry => entry.Entity is SioPanel or InputPoint or OutputPoint or Reader or Door
                                     && entry.State == EntityState.Deleted))
        {
            child.State = EntityState.Unchanged;
            if (child.Entity is Door)
            {
                child.Property(nameof(Door.LeadsToOrder)).CurrentValue = null;   // its generated name is free again
            }
        }

        return SaveAsync(cancellationToken);
    }

    private void SetExpectedRowVersion(Scp scp, byte[] expectedRowVersion) =>
        dbContext.Entry(scp).Property(AccessControlDbContext.RowVersionPropertyName).OriginalValue = expectedRowVersion;

    private async Task<Result> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(ScpErrors.ConcurrencyConflict, ScpErrors.ConcurrencyConflictMessage);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql)
        {
            // Map the violated index to the business error; anything else is unexpected and rethrown.
            if (sql.Message.Contains(ScpConfiguration.ScpNumberIndexName, StringComparison.Ordinal))
            {
                return Result.Failure(ScpErrors.DuplicateNumber, ScpErrors.DuplicateNumberMessage);
            }

            if (sql.Message.Contains(ScpConfiguration.SerialNumberIndexName, StringComparison.Ordinal))
            {
                return Result.Failure(ScpErrors.DuplicateSerial, ScpErrors.DuplicateSerialMessage);
            }

            if (sql.Message.Contains(ScpConfiguration.SiteNameIndexName, StringComparison.Ordinal))
            {
                return Result.Failure(ScpErrors.DuplicateName, ScpErrors.DuplicateNameMessage);
            }

            // Two publishes raced for the same version number, or two access points for the same number into a location:
            // the second one lost.
            if (sql.Message.Contains(ScpConfigVersionConfiguration.ScpVersionIndexName, StringComparison.Ordinal)
                || sql.Message.Contains(DoorConfiguration.LeadsToOrderIndexName, StringComparison.Ordinal))
            {
                return Result.Failure(ScpErrors.ConcurrencyConflict, ScpErrors.ConcurrencyConflictMessage);
            }

            throw;
        }
    }

}
