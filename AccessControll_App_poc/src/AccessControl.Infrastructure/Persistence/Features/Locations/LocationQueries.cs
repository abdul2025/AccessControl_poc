using AccessControl.Application.Features.Locations;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Locations;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.Locations;

internal static class LocationQueries
{
    public static IQueryable<Location> Sites(this AccessControlDbContext dbContext) =>
        dbContext.Locations.Where(location => location.Level == LocationLevel.Site);

    /// <summary>The sites with these IDs and every location inside them, ready to work out paths.</summary>
    public static async Task<LocationTree> LoadTreeAsync(
        this AccessControlDbContext dbContext,
        IReadOnlyCollection<Guid> siteIds,
        CancellationToken cancellationToken)
    {
        var nodes = await dbContext.Locations
            .AsNoTracking()
            .Where(location => siteIds.Contains(location.SiteId ?? location.Id))
            .Select(location => new LocationNode(
                location.Id,
                location.ParentId,
                location.Level,
                location.Code,
                location.Name,
                dbContext.SecurityLevels
                    .Where(level => level.Id == location.SecurityLevelId)
                    .Select(level => level.Name)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

        return new LocationTree(nodes);
    }
}
