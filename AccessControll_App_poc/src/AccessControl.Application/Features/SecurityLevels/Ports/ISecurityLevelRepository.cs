using AccessControl.Application.Features.SecurityLevels.DTOs;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;

namespace AccessControl.Application.Features.SecurityLevels.Ports;

public interface ISecurityLevelRepository
{
    /// <summary>Lowest level first.</summary>
    Task<IReadOnlyList<SecurityLevelDto>> ListAsync(CancellationToken cancellationToken);

    Task<SecurityLevelDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Loads a tracked entity for a write in the same operation.</summary>
    Task<SecurityLevel?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>All levels, tracked, lowest first — for renumbering.</summary>
    Task<List<SecurityLevel>> ListForUpdateAsync(CancellationToken cancellationToken);

    /// <summary>0 when there are no levels.</summary>
    Task<int> GetHighestRankAsync(CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken cancellationToken);

    Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken cancellationToken);

    Task<bool> IsInUseAsync(Guid id, CancellationToken cancellationToken);

    Task<Result> AddAsync(SecurityLevel level, CancellationToken cancellationToken);

    /// <summary>Fails with a concurrency error when the record changed since it was read.</summary>
    Task<Result> UpdateAsync(SecurityLevel level, byte[] expectedRowVersion, CancellationToken cancellationToken);

    /// <summary>Soft-deletes; fails with a concurrency error when the record changed since it was read.</summary>
    Task<Result> DeleteAsync(SecurityLevel level, byte[] expectedRowVersion, CancellationToken cancellationToken);

    /// <summary>Saves changes to the levels loaded with <see cref="ListForUpdateAsync"/>.</summary>
    Task<Result> SaveAsync(CancellationToken cancellationToken);
}
