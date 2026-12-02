using AccessControl.Application.Features.PendingScps.DTOs;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.PendingScps.Interfaces;

/// <summary>
/// Available controllers (spec §5.0): physical IP Client controllers that called in with an unknown serial. A user
/// creates a controller from one, links it to an existing record, or rejects it.
/// </summary>
public interface IPendingScpService
{
    Task<Result<IReadOnlyList<PendingScpDto>>> ListAsync(PendingScpView view, CancellationToken cancellationToken);

    /// <summary>How many controllers each view lists (for the view switch).</summary>
    Task<Result<PendingScpCountsDto>> CountAsync(CancellationToken cancellationToken);

    Task<Result<PendingScpDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<LinkCandidateDto>>> ListLinkCandidatesAsync(CancellationToken cancellationToken);

    /// <summary>Writes the called-in controller's serial onto <paramref name="scpId"/>; returns that controller's id.</summary>
    Task<Result<Guid>> LinkAsync(Guid id, Guid scpId, CancellationToken cancellationToken);

    Task<Result> RejectAsync(Guid id, CancellationToken cancellationToken);

    Task<Result> RestoreAsync(Guid id, CancellationToken cancellationToken);
}
