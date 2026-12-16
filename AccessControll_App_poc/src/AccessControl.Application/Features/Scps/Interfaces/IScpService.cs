using AccessControl.Application.Common.Paging;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.Scps.Interfaces;

public interface IScpService
{
    Task<Result<PagedResponse<ScpListItemDto>>> ListAsync(ScpListFilter filter, PagedRequest request, CancellationToken cancellationToken);

    Task<Result<ScpDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<SiteOptionDto>>> ListSiteOptionsAsync(CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<InstalledInOptionDto>>> ListInstalledInOptionsAsync(CancellationToken cancellationToken);

    /// <summary>The locations of one site, for access points and boards of its controllers.</summary>
    Task<Result<IReadOnlyList<ScpLocationOptionDto>>> ListLocationOptionsAsync(Guid siteId, CancellationToken cancellationToken);

    /// <summary>
    /// The SCP number suggested on the create form: the one stored in the controller when no record uses it, else the
    /// lowest free one.
    /// </summary>
    Task<Result<short>> SuggestScpNumberAsync(int storedScpId, CancellationToken cancellationToken);

    Task<Result<Guid>> CreateAsync(CreateScpDto dto, CancellationToken cancellationToken);

    Task<Result> UpdateAsync(Guid id, UpdateScpDto dto, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken);

    // Publishing (spec §3.7): the Gateway applies only published versions.

    /// <returns>The new version number.</returns>
    Task<Result<int>> PublishAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken);

    /// <summary>The SDK commands the Gateway compiled for a published version (latest when <paramref name="version"/> is null).</summary>
    Task<Result<ScpCommandListDto>> GetCommandsAsync(Guid id, int? version, CancellationToken cancellationToken);

    // Hardware layout (SIO panels and their points) — changed only through the controller aggregate.

    /// <summary>The hardware workspace: draft with roles and checks, changes since the last version, live state.</summary>
    Task<Result<ScpWorkspaceDto>> GetWorkspaceAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Monitor (or stop monitoring) the TAMPER / AC FAIL / BATT FAIL inputs of one SIO in one step.</summary>
    Task<Result> SetEnclosureMonitoringAsync(Guid scpId, Guid sioId, bool monitored, byte[] rowVersion, CancellationToken cancellationToken);

    Task<Result> AddSioAsync(Guid scpId, AddSioDto dto, CancellationToken cancellationToken);

    Task<Result> UpdateSioAsync(Guid scpId, Guid sioId, UpdateSioDto dto, CancellationToken cancellationToken);

    Task<Result> RemoveSioAsync(Guid scpId, Guid sioId, byte[] rowVersion, CancellationToken cancellationToken);

    Task<Result> UpdateInputAsync(Guid scpId, Guid inputId, UpdateInputDto dto, CancellationToken cancellationToken);

    Task<Result> UpdateOutputAsync(Guid scpId, Guid outputId, UpdateOutputDto dto, CancellationToken cancellationToken);

    // Readers and doors.

    Task<Result> AddReaderAsync(Guid scpId, ReaderWriteDto dto, CancellationToken cancellationToken);

    Task<Result> UpdateReaderAsync(Guid scpId, Guid readerId, ReaderWriteDto dto, CancellationToken cancellationToken);

    Task<Result> RemoveReaderAsync(Guid scpId, Guid readerId, byte[] rowVersion, CancellationToken cancellationToken);

    Task<Result> AddDoorAsync(Guid scpId, DoorWriteDto dto, CancellationToken cancellationToken);

    Task<Result> UpdateDoorAsync(Guid scpId, Guid doorId, DoorWriteDto dto, CancellationToken cancellationToken);

    Task<Result> RemoveDoorAsync(Guid scpId, Guid doorId, byte[] rowVersion, CancellationToken cancellationToken);
}
