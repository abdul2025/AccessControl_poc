using AccessControl.Application.Features.ScpProvisioning.DTOs;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;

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

    /// <summary>Tracked; null when the row was removed.</summary>
    Task<PendingScp?> GetPendingByIdAsync(Guid id, CancellationToken cancellationToken);

    void AddPending(PendingScp pending);

    void RemovePending(PendingScp pending);

    Task<IReadOnlyList<PendingIpServerDto>> ListPendingIpServersAsync(CancellationToken cancellationToken);

    /// <summary>IP Server records with an address, ordered by SCP number.</summary>
    Task<IReadOnlyList<IpServerTargetDto>> ListIpServerTargetsAsync(CancellationToken cancellationToken);

    /// <summary>The IP Server record with its own serial and the serial reported at its first acceptance; null if gone.</summary>
    Task<IpServerIdentityDto?> GetIpServerIdentityAsync(Guid scpId, CancellationToken cancellationToken);

    /// <summary>
    /// Creates or updates the controller's connection state: online, identity, session's driver ID, matched at, and the
    /// reported serial.
    /// </summary>
    Task RecordConnectedAsync(
        Guid scpId,
        int serialNumber,
        ControllerIdentity identity,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken);

    /// <summary>Marks the controller whose session had <paramref name="driverScpId"/> offline; false when none was online.</summary>
    Task<bool> RecordOfflineAsync(int driverScpId, DateTimeOffset nowUtc, CancellationToken cancellationToken);

    /// <summary>Runs still Running (the Gateway stopped mid-run) end as Interrupted; Applying states return to Idle.</summary>
    Task<int> CloseRunningApplyRunsAsync(string reason, DateTimeOffset nowUtc, CancellationToken cancellationToken);

    /// <summary>The controller's highest published version; null when it has none (or the controller was deleted).</summary>
    Task<ApplyTargetDto?> GetApplyTargetAsync(Guid scpId, CancellationToken cancellationToken);

    /// <summary>A compiled version with every earlier snapshot of the same controller; null when not compiled.</summary>
    Task<ApplyInputDto?> GetApplyInputAsync(Guid versionId, CancellationToken cancellationToken);

    /// <summary>Stores a Running run and sets the controller's apply state to Applying.</summary>
    Task<Guid> StartApplyRunAsync(Guid scpId, int version, DateTimeOffset nowUtc, CancellationToken cancellationToken);

    Task AddApplyStepAsync(Guid runId, ApplyStepDto step, CancellationToken cancellationToken);

    /// <summary>
    /// Ends the run and updates the controller's state: Succeeded / UpToDate → applied version = the run's version, Idle;
    /// Failed → Failed with the reason; Interrupted → Idle with the reason.
    /// </summary>
    Task FinishApplyRunAsync(
        Guid runId,
        ScpApplyOutcome outcome,
        int? failedOrder,
        string? reason,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken);
}
