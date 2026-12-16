using AccessControl.Application.Features.Scps;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Infrastructure.Persistence.Features.Locations;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.Scps;

internal static class AccessPointQueries
{
    /// <summary>Names of the access points of these controllers, by controller and ACR number (entry and paired exit).</summary>
    public static async Task<IReadOnlyDictionary<(Guid ScpId, short AcrNumber), AccessPointLabel>> LoadAccessPointLabelsAsync(
        this AccessControlDbContext dbContext,
        IReadOnlyCollection<Guid> scpIds,
        CancellationToken cancellationToken)
    {
        var doors = await dbContext.Scps
            .AsNoTracking()
            .Where(scp => scpIds.Contains(scp.Id))
            .SelectMany(scp => scp.Doors.Select(door => new
            {
                ScpId = scp.Id,
                scp.SiteId,
                door.Number,
                door.ExitAcrNumber,
                door.Name,
                door.LeadsToId,
                door.LeadsToOrder,
            }))
            .ToListAsync(cancellationToken);

        var siteIds = doors.Select(door => door.SiteId).Distinct().ToList();
        var tree = await dbContext.LoadTreeAsync(siteIds, cancellationToken);
        var organizationCodes = await dbContext.Sites()
            .AsNoTracking()
            .Where(site => siteIds.Contains(site.Id))
            .Join(dbContext.Organizations, site => site.OrganizationId, organization => organization.Id, (site, organization) => new { site.Id, organization.Code })
            .ToDictionaryAsync(row => row.Id, row => row.Code, cancellationToken);

        var labels = new Dictionary<(Guid ScpId, short AcrNumber), AccessPointLabel>();
        foreach (var door in doors)
        {
            var code = AccessPointCodes.Format(organizationCodes[door.SiteId], tree.CodesOf(door.LeadsToId), door.LeadsToOrder ?? 1);
            labels[(door.ScpId, door.Number)] = new AccessPointLabel(door.Name, AccessPointCodes.Entry(code), IsExit: false);
            if (door.ExitAcrNumber is { } exitAcr)
            {
                labels[(door.ScpId, exitAcr)] = new AccessPointLabel(door.Name, AccessPointCodes.Exit(code), IsExit: true);
            }
        }

        return labels;
    }
}
