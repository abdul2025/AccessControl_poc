using AccessControl.Application.Features.Organizations;
using AccessControl.Application.Features.Organizations.DTOs;
using AccessControl.Application.Features.Organizations.Ports;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.Organizations;

internal sealed class OrganizationRepository(AccessControlDbContext dbContext) : IOrganizationRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    // Not paged: an installation has a handful of organizations.
    public async Task<IReadOnlyList<OrganizationDto>> ListAsync(CancellationToken cancellationToken) =>
        await ToDto(dbContext.Organizations.OrderBy(organization => organization.Code).ThenBy(organization => organization.Id))
            .ToListAsync(cancellationToken);

    public Task<OrganizationDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        ToDto(dbContext.Organizations.Where(organization => organization.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public Task<Organization?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Organizations.SingleOrDefaultAsync(organization => organization.Id == id, cancellationToken);

    public Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken cancellationToken) =>
        dbContext.Organizations.AnyAsync(
            organization => organization.Code == code && (excludeId == null || organization.Id != excludeId),
            cancellationToken);

    public Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken cancellationToken) =>
        dbContext.Organizations.AnyAsync(
            organization => organization.Name == name && (excludeId == null || organization.Id != excludeId),
            cancellationToken);

    public Task<bool> HasSitesAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Locations.AnyAsync(location => location.OrganizationId == id, cancellationToken);

    public Task<Result> AddAsync(Organization organization, CancellationToken cancellationToken)
    {
        dbContext.Organizations.Add(organization);
        return SaveAsync(cancellationToken);
    }

    public Task<Result> UpdateAsync(Organization organization, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(organization, expectedRowVersion);
        return SaveAsync(cancellationToken);
    }

    public Task<Result> DeleteAsync(Organization organization, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(organization, expectedRowVersion);
        dbContext.Organizations.Remove(organization);   // the interceptor turns this into a soft delete
        return SaveAsync(cancellationToken);
    }

    private IQueryable<OrganizationDto> ToDto(IQueryable<Organization> organizations) =>
        organizations.AsNoTracking().Select(organization => new OrganizationDto(
            organization.Id,
            organization.Code,
            organization.Name,
            organization.Description,
            dbContext.Locations.Count(location => location.OrganizationId == organization.Id),
            EF.Property<byte[]>(organization, AccessControlDbContext.RowVersionPropertyName)));

    private void SetExpectedRowVersion(Organization organization, byte[] expectedRowVersion) =>
        dbContext.Entry(organization).Property(AccessControlDbContext.RowVersionPropertyName).OriginalValue = expectedRowVersion;

    private async Task<Result> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(OrganizationErrors.ConcurrencyConflict, OrganizationErrors.ConcurrencyConflictMessage);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
            && sql.Message.Contains(OrganizationConfiguration.CodeIndexName, StringComparison.Ordinal))
        {
            return Result.Failure(OrganizationErrors.DuplicateCode, OrganizationErrors.DuplicateCodeMessage);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
            && sql.Message.Contains(OrganizationConfiguration.NameIndexName, StringComparison.Ordinal))
        {
            return Result.Failure(OrganizationErrors.DuplicateName, OrganizationErrors.DuplicateNameMessage);
        }
    }
}
