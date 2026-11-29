using AccessControl.Application.Features.ScpProvisioning.DTOs;
using AccessControl.Domain.Entities;

namespace AccessControl.Application.Features.ScpProvisioning.Ports;

/// <summary>Persistence for the Gateway's provisioning work (compile now; identify / apply in milestones 4a / 4c).</summary>
public interface IScpProvisioningRepository
{
    /// <summary>Oldest first, skipping <paramref name="excludedVersionIds"/>.</summary>
    Task<IReadOnlyList<UncompiledVersionDto>> ListUncompiledVersionsAsync(
        IReadOnlyCollection<Guid> excludedVersionIds,
        int maxCount,
        CancellationToken cancellationToken);

    Task<ScpConfigVersion?> GetVersionForUpdateAsync(Guid versionId, CancellationToken cancellationToken);

    /// <summary>Saves the version's compile result together with its command rows (numbered from 1) in one transaction.</summary>
    Task SaveCompiledAsync(ScpConfigVersion version, IReadOnlyList<CompiledCommandDto> commands, CancellationToken cancellationToken);

    Task SaveAsync(CancellationToken cancellationToken);

    /// <summary>One indexed lookup — it runs inside the driver's 15 s acceptance window.</summary>
    Task<ScpMatchDto?> FindScpBySerialAsync(int serialNumber, CancellationToken cancellationToken);

    /// <summary>Tracked; null when the serial never called in before.</summary>
    Task<PendingScp?> GetPendingBySerialAsync(int serialNumber, CancellationToken cancellationToken);

    void AddPending(PendingScp pending);

    /// <summary>Creates or updates the controller's connection state: online, identity, session's driver ID, matched at.</summary>
    Task RecordConnectedAsync(
        Guid scpId,
        ControllerIdentity identity,
        double clockOffsetSeconds,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken);

    /// <summary>Marks the controller whose session had <paramref name="driverScpId"/> offline; false when none was online.</summary>
    Task<bool> RecordOfflineAsync(int driverScpId, DateTimeOffset nowUtc, CancellationToken cancellationToken);
}
