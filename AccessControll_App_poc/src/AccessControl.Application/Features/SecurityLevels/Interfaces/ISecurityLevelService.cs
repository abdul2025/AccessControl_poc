using AccessControl.Application.Features.SecurityLevels.DTOs;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.SecurityLevels.Interfaces;

public interface ISecurityLevelService
{
    /// <summary>Lowest level first.</summary>
    Task<Result<IReadOnlyList<SecurityLevelDto>>> ListAsync(CancellationToken cancellationToken);

    Task<Result<SecurityLevelDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The new level starts as the highest; move it down where needed.</summary>
    Task<Result<Guid>> CreateAsync(CreateSecurityLevelDto dto, CancellationToken cancellationToken);

    Task<Result> UpdateAsync(Guid id, UpdateSecurityLevelDto dto, CancellationToken cancellationToken);

    /// <summary>Swaps the level with the next higher or lower one.</summary>
    Task<Result> MoveAsync(Guid id, bool higher, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken);
}
