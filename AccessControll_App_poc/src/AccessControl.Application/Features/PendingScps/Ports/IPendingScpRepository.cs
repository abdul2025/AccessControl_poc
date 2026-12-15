using AccessControl.Application.Features.PendingScps.DTOs;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;

namespace AccessControl.Application.Features.PendingScps.Ports;

public interface IPendingScpRepository
{
    Task<IReadOnlyList<PendingScpDto>> ListAsync(PendingScpView view, CancellationToken cancellationToken);

    Task<PendingScpCountsDto> CountAsync(CancellationToken cancellationToken);

    Task<PendingScpDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    void Add(PendingScp pending);

    void Remove(PendingScp pending);

    /// <summary>True when an IP Server row of this list already has the address.</summary>
    Task<bool> IsAddressListedAsync(string ipAddress, int port, CancellationToken cancellationToken);

    /// <summary>The IP Server controller record at this address; <c>null</c> when there is none.</summary>
    Task<LinkedScpDto?> FindIpServerScpAsync(string ipAddress, int port, CancellationToken cancellationToken);

    Task<PendingScp?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>True when a (not deleted) controller record carries this serial — the same rule as the "Linked" view.</summary>
    Task<bool> IsLinkedAsync(int serialNumber, CancellationToken cancellationToken);

    Task<IReadOnlyList<LinkCandidateDto>> ListLinkCandidatesAsync(CancellationToken cancellationToken);

    /// <summary>The controller record only (no hardware children), tracked for update.</summary>
    Task<Scp?> GetScpForLinkAsync(Guid scpId, CancellationToken cancellationToken);

    /// <summary>
    /// Saves; a serial that another record took meanwhile, or a row changed or deleted meanwhile, becomes a failure,
    /// not an exception.
    /// </summary>
    Task<Result> SaveAsync(CancellationToken cancellationToken);
}
