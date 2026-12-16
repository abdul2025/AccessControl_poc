using AccessControl.Application.Features.PendingScps;
using AccessControl.Application.Features.PendingScps.DTOs;
using AccessControl.Application.Features.PendingScps.Ports;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;
using AccessControl.Infrastructure.Persistence.Features.Scps;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.PendingScps;

internal sealed class PendingScpRepository(AccessControlDbContext dbContext) : IPendingScpRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public async Task<IReadOnlyList<PendingScpDto>> ListAsync(PendingScpView view, CancellationToken cancellationToken) =>
        await Project(InView(view).OrderByDescending(pending => pending.LastSeenAtUtc)).ToListAsync(cancellationToken);

    public async Task<PendingScpCountsDto> CountAsync(CancellationToken cancellationToken) =>
        new(
            await InView(PendingScpView.Available).CountAsync(cancellationToken),
            await InView(PendingScpView.Linked).CountAsync(cancellationToken),
            await InView(PendingScpView.Rejected).CountAsync(cancellationToken));

    private IQueryable<PendingScp> InView(PendingScpView view)
    {
        // "Linked" is derived: a (not deleted) controller record carries the serial. Records and rows without a serial
        // must not match each other (EF compares null with null as equal).
        var pendings = dbContext.Set<PendingScp>().AsNoTracking();
        return view switch
        {
            PendingScpView.Linked => pendings.Where(pending => dbContext.Scps.Any(scp => scp.SerialNumber != null && scp.SerialNumber == pending.SerialNumber)),
            PendingScpView.Rejected => pendings.Where(pending => pending.Status == PendingScpStatus.Rejected
                && !dbContext.Scps.Any(scp => scp.SerialNumber != null && scp.SerialNumber == pending.SerialNumber)),
            _ => pendings.Where(pending => pending.Status == PendingScpStatus.Pending
                && !dbContext.Scps.Any(scp => scp.SerialNumber != null && scp.SerialNumber == pending.SerialNumber)),
        };
    }

    public Task<PendingScpDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Project(dbContext.Set<PendingScp>().AsNoTracking().Where(pending => pending.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public void Add(PendingScp pending) => dbContext.Set<PendingScp>().Add(pending);

    public void Remove(PendingScp pending) => dbContext.Set<PendingScp>().Remove(pending);

    public Task<bool> IsAddressListedAsync(string ipAddress, int port, CancellationToken cancellationToken) =>
        dbContext.Set<PendingScp>().AnyAsync(pending =>
            pending.IpAddress == ipAddress && pending.Port == port
            && (pending.SerialNumber == null || !dbContext.Scps.Any(scp => scp.SerialNumber == pending.SerialNumber)), cancellationToken);

    public Task<LinkedScpDto?> FindIpServerScpAsync(string ipAddress, int port, CancellationToken cancellationToken) =>
        dbContext.Scps
            .AsNoTracking()
            .Where(scp => scp.ConnectionMode == ConnectionMode.IpServer && scp.IpAddress == ipAddress && scp.Port == port)
            .OrderBy(scp => scp.ScpNumber)
            .Select(scp => new LinkedScpDto(scp.Id, scp.ScpNumber, scp.Name))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<PendingScp?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Set<PendingScp>().SingleOrDefaultAsync(pending => pending.Id == id, cancellationToken);

    public Task<bool> IsLinkedAsync(int serialNumber, CancellationToken cancellationToken) =>
        dbContext.Scps.AnyAsync(scp => scp.SerialNumber == serialNumber, cancellationToken);

    public async Task<IReadOnlyList<LinkCandidateDto>> ListLinkCandidatesAsync(CancellationToken cancellationToken) =>
        await dbContext.Scps
            .AsNoTracking()
            .Where(scp => scp.ConnectionMode == ConnectionMode.IpClient && scp.SerialNumber == null)
            .Join(dbContext.Locations, scp => scp.SiteId, site => site.Id, (scp, site) => new { scp, SiteName = site.Name })
            .OrderBy(item => item.scp.ScpNumber)
            .Select(item => new LinkCandidateDto(item.scp.Id, item.scp.ScpNumber, item.scp.Name, item.SiteName))
            .ToListAsync(cancellationToken);

    public Task<Scp?> GetScpForLinkAsync(Guid scpId, CancellationToken cancellationToken) =>
        dbContext.Scps.SingleOrDefaultAsync(scp => scp.Id == scpId, cancellationToken);

    public async Task<Result> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException exception)
        {
            // PendingScp has no row version, so for Reject / Restore this only means the row was deleted; for Link it
            // is the controller record (row version) that changed or was deleted.
            return exception.Entries.Any(entry => entry.Entity is PendingScp)
                ? Result.Failure(PendingScpErrors.NotFound, PendingScpErrors.NotFoundMessage)
                : Result.Failure(PendingScpErrors.ScpNotFound, "The controller record was changed or deleted meanwhile. Reload and try again.");
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
            && sql.Message.Contains(ScpConfiguration.SerialNumberIndexName, StringComparison.Ordinal))
        {
            return Result.Failure(PendingScpErrors.SerialTaken, PendingScpErrors.SerialTakenMessage);
        }
    }

    private IQueryable<PendingScpDto> Project(IQueryable<PendingScp> pendings) =>
        pendings
            .Select(pending => new PendingScpDto(
                pending.Id,
                pending.SerialNumber,
                pending.ConnectionMode,
                pending.IpAddress,
                pending.Port,
                pending.IsConnecting,
                pending.LastConnectionError,
                pending.DeviceId,
                pending.DeviceName,
                pending.FirmwareVersion,
                pending.MacAddress,
                pending.ReportedScpId,
                pending.DriverScpId,
                pending.DeviceVersion,
                pending.DipSwitchesAtPowerUp,
                pending.DipSwitchesCurrent,
                pending.TlsStatus,
                pending.CardCapacity,
                pending.CardsStored,
                pending.ClockOffsetSeconds,
                pending.FirstSeenAtUtc,
                pending.LastSeenAtUtc,
                pending.Status,
                dbContext.Scps
                    .Where(scp => scp.SerialNumber != null && scp.SerialNumber == pending.SerialNumber)
                    .Select(scp => new LinkedScpDto(scp.Id, scp.ScpNumber, scp.Name))
                    .FirstOrDefault()));
}
