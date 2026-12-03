using AccessControl.Application.Features.CardFormats;
using AccessControl.Application.Features.CardFormats.DTOs;
using AccessControl.Application.Features.CardFormats.Ports;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.CardFormats;

internal sealed class CardFormatRepository(AccessControlDbContext dbContext) : ICardFormatRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public async Task<IReadOnlyList<CardFormatDto>> ListAsync(CancellationToken cancellationToken) =>
        await Project(dbContext.Set<CardFormat>().AsNoTracking().OrderBy(format => format.Number)).ToListAsync(cancellationToken);

    public Task<CardFormatDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Project(dbContext.Set<CardFormat>().AsNoTracking().Where(format => format.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public Task<CardFormat?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Set<CardFormat>().SingleOrDefaultAsync(format => format.Id == id, cancellationToken);

    public async Task<IReadOnlyList<short>> ListUsedNumbersAsync(CancellationToken cancellationToken) =>
        await dbContext.Set<CardFormat>().AsNoTracking().Select(format => format.Number).ToListAsync(cancellationToken);

    public Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken cancellationToken) =>
        dbContext.Set<CardFormat>()
            .AsNoTracking()
            .AnyAsync(format => format.Name == name && (excludeId == null || format.Id != excludeId), cancellationToken);

    public Task<Result> AddAsync(CardFormat format, CancellationToken cancellationToken)
    {
        dbContext.Set<CardFormat>().Add(format);
        return SaveAsync(cancellationToken);
    }

    public Task<Result> UpdateAsync(CardFormat format, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(format, expectedRowVersion);
        return SaveAsync(cancellationToken);
    }

    public Task<Result> DeleteAsync(CardFormat format, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        SetExpectedRowVersion(format, expectedRowVersion);
        dbContext.Set<CardFormat>().Remove(format);   // the interceptor turns this into a soft delete
        return SaveAsync(cancellationToken);
    }

    private static IQueryable<CardFormatDto> Project(IQueryable<CardFormat> query) =>
        query.Select(format => new CardFormatDto(
            format.Id,
            format.Number,
            format.Name,
            format.FacilityCode,
            format.Offset,
            format.Flags,
            new WiegandLayout(
                format.Bits,
                format.EvenParityLength,
                format.EvenParityStart,
                format.OddParityLength,
                format.OddParityStart,
                format.FacilityLength,
                format.FacilityStart,
                format.CardNumberLength,
                format.CardNumberStart,
                format.IssueCodeLength,
                format.IssueCodeStart),
            format.CreatedAtUtc,
            format.CreatedBy,
            format.UpdatedAtUtc,
            format.UpdatedBy,
            EF.Property<byte[]>(format, AccessControlDbContext.RowVersionPropertyName)));

    private void SetExpectedRowVersion(CardFormat format, byte[] expectedRowVersion) =>
        dbContext.Entry(format).Property(AccessControlDbContext.RowVersionPropertyName).OriginalValue = expectedRowVersion;

    private async Task<Result> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(CardFormatErrors.ConcurrencyConflict, CardFormatErrors.ConcurrencyConflictMessage);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception, CardFormatConfiguration.NameIndexName))
        {
            return Result.Failure(CardFormatErrors.DuplicateName, CardFormatErrors.DuplicateNameMessage);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception, CardFormatConfiguration.NumberIndexName))
        {
            // Someone else took the same free number a moment earlier.
            return Result.Failure(CardFormatErrors.ConcurrencyConflict, CardFormatErrors.ConcurrencyConflictMessage);
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception, string indexName) =>
        exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
        && sql.Message.Contains(indexName, StringComparison.Ordinal);
}
