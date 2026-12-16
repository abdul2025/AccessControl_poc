using AccessControl.Application.Features.SecurityLevels;
using AccessControl.Application.Features.SecurityLevels.DTOs;
using AccessControl.Application.Features.SecurityLevels.Ports;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.SecurityLevels;

internal sealed class SecurityLevelRepository(AccessControlDbContext dbContext) : ISecurityLevelRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public async Task<IReadOnlyList<SecurityLevelDto>> ListAsync(CancellationToken cancellationToken) =>
        await ToDto(InOrder()).ToListAsync(cancellationToken);

    public Task<SecurityLevelDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        ToDto(dbContext.SecurityLevels.Where(level => level.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public Task<SecurityLevel?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.SecurityLevels.SingleOrDefaultAsync(level => level.Id == id, cancellationToken);

    public Task<List<SecurityLevel>> ListForUpdateAsync(CancellationToken cancellationToken) =>
        InOrder().ToListAsync(cancellationToken);

    public async Task<int> GetHighestRankAsync(CancellationToken cancellationToken) =>
        await dbContext.SecurityLevels.MaxAsync(level => (int?)level.Rank, cancellationToken) ?? 0;

    public Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken cancellationToken) =>
        dbContext.SecurityLevels.AnyAsync(
            level => level.Code == code && (excludeId == null || level.Id != excludeId),
            cancellationToken);

    public Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken cancellationToken) =>
        dbContext.SecurityLevels.AnyAsync(
            level => level.Name == name && (excludeId == null || level.Id != excludeId),
            cancellationToken);

    public Task<bool> IsInUseAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Locations.AnyAsync(location => location.SecurityLevelId == id, cancellationToken);

    public Task<Result> AddAsync(SecurityLevel level, CancellationToken cancellationToken)
    {
        dbContext.SecurityLevels.Add(level);
        return SaveAsync(cancellationToken);
    }

    public Task<Result> UpdateAsync(SecurityLevel level, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(level, expectedRowVersion);
        return SaveAsync(cancellationToken);
    }

    public Task<Result> DeleteAsync(SecurityLevel level, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(level, expectedRowVersion);
        dbContext.SecurityLevels.Remove(level);   // the interceptor turns this into a soft delete
        return SaveAsync(cancellationToken);
    }

    public async Task<Result> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(SecurityLevelErrors.ConcurrencyConflict, SecurityLevelErrors.ConcurrencyConflictMessage);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
            && sql.Message.Contains(SecurityLevelConfiguration.CodeIndexName, StringComparison.Ordinal))
        {
            return Result.Failure(SecurityLevelErrors.DuplicateCode, SecurityLevelErrors.DuplicateCodeMessage);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
            && sql.Message.Contains(SecurityLevelConfiguration.NameIndexName, StringComparison.Ordinal))
        {
            return Result.Failure(SecurityLevelErrors.DuplicateName, SecurityLevelErrors.DuplicateNameMessage);
        }
    }

    private IQueryable<SecurityLevel> InOrder() =>
        dbContext.SecurityLevels.OrderBy(level => level.Rank).ThenBy(level => level.Id);

    private IQueryable<SecurityLevelDto> ToDto(IQueryable<SecurityLevel> levels) =>
        levels.AsNoTracking().Select(level => new SecurityLevelDto(
            level.Id,
            level.Code,
            level.Name,
            level.Rank,
            level.ReviewMonths,
            level.OwnerMustApprove,
            level.Description,
            dbContext.Locations.Count(location => location.SecurityLevelId == level.Id),
            EF.Property<byte[]>(level, AccessControlDbContext.RowVersionPropertyName)));

    private void SetExpectedRowVersion(SecurityLevel level, byte[] expectedRowVersion) =>
        dbContext.Entry(level).Property(AccessControlDbContext.RowVersionPropertyName).OriginalValue = expectedRowVersion;
}
