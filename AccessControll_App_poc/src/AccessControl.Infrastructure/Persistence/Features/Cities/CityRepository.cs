using AccessControl.Application.Features.Cities;
using AccessControl.Application.Features.Cities.DTOs;
using AccessControl.Application.Features.Cities.Ports;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.Cities;

internal sealed class CityRepository(AccessControlDbContext dbContext) : ICityRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    // Not paged: an installation has a handful of cities.
    public async Task<IReadOnlyList<CityDto>> ListAsync(CancellationToken cancellationToken) =>
        await ToDto(dbContext.Cities.OrderBy(city => city.Code).ThenBy(city => city.Id))
            .ToListAsync(cancellationToken);

    public Task<CityDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        ToDto(dbContext.Cities.Where(city => city.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public Task<City?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Cities.SingleOrDefaultAsync(city => city.Id == id, cancellationToken);

    public Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken cancellationToken) =>
        dbContext.Cities.AnyAsync(
            city => city.Code == code && (excludeId == null || city.Id != excludeId),
            cancellationToken);

    public Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken cancellationToken) =>
        dbContext.Cities.AnyAsync(
            city => city.Name == name && (excludeId == null || city.Id != excludeId),
            cancellationToken);

    public Task<bool> HasSitesAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Locations.AnyAsync(location => location.CityId == id, cancellationToken);

    public Task<Result> AddAsync(City city, CancellationToken cancellationToken)
    {
        dbContext.Cities.Add(city);
        return SaveAsync(cancellationToken);
    }

    public Task<Result> UpdateAsync(City city, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(city, expectedRowVersion);
        return SaveAsync(cancellationToken);
    }

    public Task<Result> DeleteAsync(City city, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(city, expectedRowVersion);
        dbContext.Cities.Remove(city);   // the interceptor turns this into a soft delete
        return SaveAsync(cancellationToken);
    }

    private IQueryable<CityDto> ToDto(IQueryable<City> cities) =>
        cities.AsNoTracking().Select(city => new CityDto(
            city.Id,
            city.Code,
            city.Name,
            dbContext.Locations.Count(location => location.CityId == city.Id),
            EF.Property<byte[]>(city, AccessControlDbContext.RowVersionPropertyName)));

    private void SetExpectedRowVersion(City city, byte[] expectedRowVersion) =>
        dbContext.Entry(city).Property(AccessControlDbContext.RowVersionPropertyName).OriginalValue = expectedRowVersion;

    private async Task<Result> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(CityErrors.ConcurrencyConflict, CityErrors.ConcurrencyConflictMessage);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
            && sql.Message.Contains(CityConfiguration.CodeIndexName, StringComparison.Ordinal))
        {
            return Result.Failure(CityErrors.DuplicateCode, CityErrors.DuplicateCodeMessage);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
            && sql.Message.Contains(CityConfiguration.NameIndexName, StringComparison.Ordinal))
        {
            return Result.Failure(CityErrors.DuplicateName, CityErrors.DuplicateNameMessage);
        }
    }
}
