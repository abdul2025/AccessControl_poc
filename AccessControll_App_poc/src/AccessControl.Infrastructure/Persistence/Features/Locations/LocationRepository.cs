using AccessControl.Application.Common.Paging;
using AccessControl.Application.Features.Locations;
using AccessControl.Application.Features.Locations.DTOs;
using AccessControl.Application.Features.Locations.Ports;
using AccessControl.Application.Features.Scps;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Locations;
using AccessControl.Domain.Enums.Scps;
using AccessControl.Infrastructure.Persistence.Features.ScpProvisioning;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.Locations;

internal sealed class LocationRepository(AccessControlDbContext dbContext) : ILocationRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public async Task<PagedResponse<LocationListItemDto>> ListAsync(
        LocationListFilter filter,
        PagedRequest request,
        CancellationToken cancellationToken)
    {
        var query =
            from location in dbContext.Locations.AsNoTracking()
            join site in dbContext.Locations on location.SiteId ?? location.Id equals site.Id
            join organization in dbContext.Organizations on site.OrganizationId equals organization.Id
            from city in dbContext.Cities.Where(city => city.Id == site.CityId).DefaultIfEmpty()
            select new { location, site, organization, city };

        if (filter.OrganizationId is { } organizationId)
        {
            query = query.Where(row => row.organization.Id == organizationId);
        }

        if (filter.CityId is { } cityId)
        {
            query = query.Where(row => row.site.CityId == cityId);
        }

        // EF Core escapes LIKE wildcards in the term; the column collation makes it case-insensitive.
        query = filter.Search is { } search
            ? query.Where(row => row.location.Code.Contains(search)
                || row.location.Name.Contains(search)
                || (row.location.Level == LocationLevel.Site && row.city != null && row.city.Name.Contains(search)))
            : query.Where(row => row.location.Level == LocationLevel.Site);

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(row => row.organization.Code)
            .ThenBy(row => row.city!.Name)
            .ThenBy(row => row.site.Code)
            .ThenBy(row => row.site.Id)
            .ThenBy(row => row.location.Level)
            .ThenBy(row => row.location.Code)
            .ThenBy(row => row.location.Id)
            .Skip(request.Skip)
            .Take(request.PageSize)
            .Select(row => new
            {
                row.location.Id,
                row.location.Level,
                row.location.Name,
                SiteId = row.site.Id,
                CityName = row.city == null ? null : row.city.Name,
                OrganizationCode = row.organization.Code,
                LocationCount = dbContext.Locations.Count(inside => inside.SiteId == row.location.Id),
                ScpCount = dbContext.Scps.Count(scp => scp.SiteId == row.location.Id || scp.InstalledInId == row.location.Id),
            })
            .ToListAsync(cancellationToken);

        var tree = await dbContext.LoadTreeAsync(rows.Select(row => row.SiteId).Distinct().ToList(), cancellationToken);
        var items = rows
            .Select(row => new LocationListItemDto(
                row.Id,
                row.Level,
                tree.PathOf(row.Id),
                row.Name,
                row.CityName,
                row.OrganizationCode,
                row.LocationCount,
                row.Level == LocationLevel.Site ? tree.Inside(row.Id) : [],
                row.ScpCount))
            .ToList();

        return new PagedResponse<LocationListItemDto>(items, request.Page, request.PageSize, totalCount);
    }

    public async Task<LocationDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await (
            from location in dbContext.Locations.AsNoTracking()
            where location.Id == id
            join site in dbContext.Locations on location.SiteId ?? location.Id equals site.Id
            join organization in dbContext.Organizations on site.OrganizationId equals organization.Id
            from city in dbContext.Cities.Where(city => city.Id == site.CityId).DefaultIfEmpty()
            select new
            {
                Location = location,
                site.CityId,
                CityName = city == null ? null : city.Name,
                SiteId = site.Id,
                Organization = organization,
                RowVersion = EF.Property<byte[]>(location, AccessControlDbContext.RowVersionPropertyName),
            }).SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var tree = await dbContext.LoadTreeAsync([row.SiteId], cancellationToken);
        var node = tree[id];

        return new LocationDto(
            id,
            row.Location.Level,
            row.Location.Code,
            row.Location.Name,
            row.CityId,
            row.CityName,
            row.Location.Description,
            row.Organization.Id,
            row.Organization.Code,
            row.Organization.Name,
            tree.AncestorsOf(node)
                .Select(ancestor => new LocationRefDto(ancestor.Id, ancestor.Level, ancestor.Code, ancestor.Name))
                .ToList(),
            row.Location.SecurityLevelId,
            tree.SecurityLevelNameOf(node),
            tree.Inside(id),
            tree.AllowedInside(node),
            await ListScpsAsync(id, cancellationToken),
            await ListBoardsAsync(id, cancellationToken),
            await ListAccessPointsAsync(id, row.Organization.Code, tree, cancellationToken),
            row.Location.CreatedAtUtc,
            row.Location.CreatedBy,
            row.Location.UpdatedAtUtc,
            row.Location.UpdatedBy,
            row.RowVersion);
    }

    public Task<Location?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Locations.AsNoTracking().SingleOrDefaultAsync(location => location.Id == id, cancellationToken);

    public Task<Location?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Locations.SingleOrDefaultAsync(location => location.Id == id, cancellationToken);

    public Task<bool> OrganizationExistsAsync(Guid organizationId, CancellationToken cancellationToken) =>
        dbContext.Organizations.AnyAsync(organization => organization.Id == organizationId, cancellationToken);

    public Task<bool> CityExistsAsync(Guid cityId, CancellationToken cancellationToken) =>
        dbContext.Cities.AnyAsync(city => city.Id == cityId, cancellationToken);

    public Task<bool> SecurityLevelExistsAsync(Guid securityLevelId, CancellationToken cancellationToken) =>
        dbContext.SecurityLevels.AnyAsync(level => level.Id == securityLevelId, cancellationToken);

    public Task<bool> CodeExistsBesideAsync(Location location, Guid? excludeId, CancellationToken cancellationToken) =>
        Beside(location, excludeId).AnyAsync(other => other.Code == location.Code, cancellationToken);

    public Task<bool> NameExistsBesideAsync(Location location, Guid? excludeId, CancellationToken cancellationToken) =>
        Beside(location, excludeId).AnyAsync(other => other.Name == location.Name, cancellationToken);

    public Task<bool> AccessPointNumberExistsAsync(Guid leadsToId, short number, CancellationToken cancellationToken) =>
        dbContext.Scps.AnyAsync(
            scp => scp.Doors.Any(door => door.LeadsToId == leadsToId && door.LeadsToOrder == number),
            cancellationToken);

    public Task<bool> HasLocationsInsideAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Locations.AnyAsync(location => location.ParentId == id, cancellationToken);

    public Task<bool> HasScpsAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Scps.AnyAsync(
            scp => scp.SiteId == id || scp.InstalledInId == id || scp.SioPanels.Any(panel => panel.InstalledInId == id),
            cancellationToken);

    public Task<bool> HasAccessPointsAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Scps.AnyAsync(scp => scp.Doors.Any(door => door.LeadsToId == id || door.FromId == id), cancellationToken);

    public Task<Result> AddAsync(Location location, CancellationToken cancellationToken)
    {
        dbContext.Locations.Add(location);
        return SaveAsync(cancellationToken);
    }

    public Task<Result> UpdateAsync(Location location, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(location, expectedRowVersion);
        return SaveAsync(cancellationToken);
    }

    public Task<Result> DeleteAsync(Location location, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(location, expectedRowVersion);
        dbContext.Locations.Remove(location);   // the interceptor turns this into a soft delete
        return SaveAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<LocationScpItemDto>> ListScpsAsync(Guid locationId, CancellationToken cancellationToken)
    {
        var states = dbContext.Set<ScpConnectionStateRecord>();
        var rows = await dbContext.Scps
            .AsNoTracking()
            .Where(scp => scp.SiteId == locationId || scp.InstalledInId == locationId)
            .OrderBy(scp => scp.ScpNumber)
            .ThenBy(scp => scp.Id)
            .Select(scp => new
            {
                scp.Id,
                scp.Name,
                scp.ScpNumber,
                scp.ConnectionMode,
                scp.PublishedVersion,
                AppliedVersion = states.Where(state => state.ScpId == scp.Id).Select(state => state.AppliedVersion).FirstOrDefault(),
                ApplyState = states.Where(state => state.ScpId == scp.Id).Select(state => (ScpApplyState?)state.ApplyState).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new LocationScpItemDto(
                row.Id,
                row.Name,
                row.ScpNumber,
                row.ConnectionMode,
                ScpSyncStatuses.Derive(row.PublishedVersion, row.AppliedVersion, row.ApplyState)))
            .ToList();
    }

    private async Task<IReadOnlyList<LocationBoardItemDto>> ListBoardsAsync(Guid locationId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.Scps
            .AsNoTracking()
            .SelectMany(scp => scp.SioPanels
                .Where(panel => panel.InstalledInId == locationId)
                .Select(panel => new { scp.Id, ScpName = scp.Name, scp.ScpNumber, panel.Number, panel.Model, panel.Name }))
            .OrderBy(row => row.ScpNumber)
            .ThenBy(row => row.Number)
            .ToListAsync(cancellationToken);

        return rows.Select(row => new LocationBoardItemDto(row.Id, row.ScpName, row.Number, row.Model, row.Name)).ToList();
    }

    private async Task<IReadOnlyList<LocationAccessPointItemDto>> ListAccessPointsAsync(
        Guid locationId,
        string organizationCode,
        LocationTree tree,
        CancellationToken cancellationToken)
    {
        var rows = await dbContext.Scps
            .AsNoTracking()
            .SelectMany(scp => scp.Doors
                .Where(door => door.LeadsToId == locationId || door.FromId == locationId)
                .Select(door => new
                {
                    ScpId = scp.Id,
                    ScpName = scp.Name,
                    door.Number,
                    door.Name,
                    door.LeadsToId,
                    door.LeadsToOrder,
                    door.FromId,
                    door.Purpose,
                }))
            .ToListAsync(cancellationToken);

        return rows
            .Select(row =>
            {
                var leadsHere = row.LeadsToId == locationId;
                var otherSide = leadsHere ? row.FromId : row.LeadsToId;
                return new LocationAccessPointItemDto(
                    row.ScpId,
                    row.ScpName,
                    row.Number,
                    row.Name,
                    AccessPointCodes.Format(organizationCode, tree.CodesOf(row.LeadsToId), row.LeadsToOrder ?? 1),
                    row.Purpose,
                    leadsHere,
                    otherSide is { } other ? tree.LabelOf(other) : null);
            })
            .OrderByDescending(item => item.LeadsHere)
            .ThenBy(item => item.Code, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The other locations with the same parent, or the other sites of the same organization.</summary>
    private IQueryable<Location> Beside(Location location, Guid? excludeId)
    {
        var parentId = location.ParentId;
        var organizationId = location.OrganizationId;
        var siblings = parentId is null
            ? dbContext.Locations.Where(other => other.OrganizationId == organizationId)
            : dbContext.Locations.Where(other => other.ParentId == parentId);

        return siblings.AsNoTracking().Where(other => excludeId == null || other.Id != excludeId);
    }

    private void SetExpectedRowVersion(Location location, byte[] expectedRowVersion) =>
        dbContext.Entry(location).Property(AccessControlDbContext.RowVersionPropertyName).OriginalValue = expectedRowVersion;

    private async Task<Result> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(LocationErrors.ConcurrencyConflict, LocationErrors.ConcurrencyConflictMessage);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
            && (sql.Message.Contains(LocationConfiguration.SiteCodeIndexName, StringComparison.Ordinal)
                || sql.Message.Contains(LocationConfiguration.InsideCodeIndexName, StringComparison.Ordinal)))
        {
            return Result.Failure(LocationErrors.DuplicateCode, LocationErrors.DuplicateCodeMessage);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
            && (sql.Message.Contains(LocationConfiguration.SiteNameIndexName, StringComparison.Ordinal)
                || sql.Message.Contains(LocationConfiguration.InsideNameIndexName, StringComparison.Ordinal)))
        {
            return Result.Failure(LocationErrors.DuplicateName, LocationErrors.DuplicateNameMessage);
        }
    }
}
