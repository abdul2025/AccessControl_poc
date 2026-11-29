using AccessControl.Application.Features.PendingScps.DTOs;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;

namespace AccessControl.Application.Features.PendingScps.Ports;

public interface IPendingScpRepository
{
    Task<IReadOnlyList<PendingScpDto>> ListAsync(PendingScpView view, CancellationToken cancellationToken);

    Task<PendingScpDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<PendingScp?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<LinkCandidateDto>> ListLinkCandidatesAsync(CancellationToken cancellationToken);

    /// <summary>The controller record only (no hardware children), tracked for update.</summary>
    Task<Scp?> GetScpForLinkAsync(Guid scpId, CancellationToken cancellationToken);

    /// <summary>Saves; a serial that another record took meanwhile becomes a failure, not an exception.</summary>
    Task<Result> SaveAsync(CancellationToken cancellationToken);
}
