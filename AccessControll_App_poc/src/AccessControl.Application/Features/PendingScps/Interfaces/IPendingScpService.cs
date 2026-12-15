using AccessControl.Application.Features.PendingScps.DTOs;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.PendingScps.Interfaces;

/// <summary>
/// Available controllers (spec §5.0): physical controllers on no controller record — IP Client ones that called in and
/// IP Server ones a user connected to by address. A user creates a controller from one, links an IP Client one to an
/// existing record, or rejects / removes it.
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

    /// <summary>
    /// Adds an IP Server controller by address. Only this list changes: the Gateway connects within ~10 s, reads the ID
    /// report and disconnects.
    /// </summary>
    Task<Result<Guid>> ConnectIpServerAsync(string? ipAddress, int? port, CancellationToken cancellationToken);

    /// <summary>Reads an IP Server controller's ID report again.</summary>
    Task<Result> ReconnectAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Takes an IP Server controller off the list (it is never discovered, so there is nothing to ignore).</summary>
    Task<Result> RemoveAsync(Guid id, CancellationToken cancellationToken);

    Task<Result> RejectAsync(Guid id, CancellationToken cancellationToken);

    Task<Result> RestoreAsync(Guid id, CancellationToken cancellationToken);
}
