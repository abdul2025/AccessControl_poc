using AccessControl.Application.Features.CardFormats.DTOs;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;

namespace AccessControl.Application.Features.CardFormats.Ports;

public interface ICardFormatRepository
{
    Task<IReadOnlyList<CardFormatDto>> ListAsync(CancellationToken cancellationToken);

    Task<CardFormatDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Loads a tracked entity for a write in the same operation.</summary>
    Task<CardFormat?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Numbers held by formats that are not deleted.</summary>
    Task<IReadOnlyList<short>> ListUsedNumbersAsync(CancellationToken cancellationToken);

    Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken cancellationToken);

    Task<Result> AddAsync(CardFormat format, CancellationToken cancellationToken);

    /// <summary>Fails with a concurrency error when the record changed since it was read.</summary>
    Task<Result> UpdateAsync(CardFormat format, byte[] expectedRowVersion, CancellationToken cancellationToken);

    /// <summary>Soft-deletes; fails with a concurrency error when the record changed since it was read.</summary>
    Task<Result> DeleteAsync(CardFormat format, byte[] expectedRowVersion, CancellationToken cancellationToken);
}
