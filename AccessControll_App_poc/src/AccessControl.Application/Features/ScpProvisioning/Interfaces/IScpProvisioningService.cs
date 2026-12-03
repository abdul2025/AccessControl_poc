using AccessControl.Application.Features.ScpProvisioning.DTOs;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.ScpProvisioning.Interfaces;

/// <summary>
/// Database side of the Gateway's provisioning work (docs/plans/step-4-publish-and-provisioning.md §3.3). Used only
/// by the Gateway; the HID-specific work (compiling, sending) stays in Infrastructure.Aero.
/// </summary>
public interface IScpProvisioningService
{
    /// <summary>Published versions without a command list, oldest first.</summary>
    Task<IReadOnlyList<UncompiledVersionDto>> ListUncompiledVersionsAsync(
        IReadOnlyCollection<Guid> excludedVersionIds,
        int maxCount,
        CancellationToken cancellationToken);

    Task<Result> SaveCompiledCommandsAsync(
        Guid versionId,
        IReadOnlyList<CompiledCommandDto> commands,
        string commandHash,
        CancellationToken cancellationToken);

    Task<Result> SaveCompileErrorAsync(Guid versionId, string error, CancellationToken cancellationToken);

    /// <summary>
    /// A controller called in (ID report). Known serial → <see cref="IdentifyOutcome.Matched"/> with the record (no write,
    /// so acceptance can start within the driver's 15 s); unknown → stored as an available controller.
    /// </summary>
    Task<IdentifyResultDto> IdentifyAsync(int serialNumber, ControllerIdentity identity, CancellationToken cancellationToken);

    /// <summary>After acceptance was posted: the controller is online under <see cref="ControllerIdentity.DriverScpId"/>.</summary>
    Task RecordConnectedAsync(Guid scpId, ControllerIdentity identity, CancellationToken cancellationToken);

    /// <summary>The driver reported the session lost; false when no accepted controller had that driver ID.</summary>
    Task<bool> RecordOfflineAsync(int driverScpId, CancellationToken cancellationToken);

    /// <summary>At Gateway start: runs left Running by the previous process end as Interrupted.</summary>
    Task<int> CloseRunningApplyRunsAsync(CancellationToken cancellationToken);

    /// <summary>The controller's latest published version and its applied version; null when nothing is published.</summary>
    Task<ApplyTargetDto?> GetApplyTargetAsync(Guid scpId, CancellationToken cancellationToken);

    Task<ApplyInputDto?> GetApplyInputAsync(Guid versionId, CancellationToken cancellationToken);

    Task<Guid> StartApplyRunAsync(Guid scpId, int version, CancellationToken cancellationToken);

    Task RecordApplyStepAsync(Guid runId, ApplyStepDto step, CancellationToken cancellationToken);

    Task FinishApplyRunAsync(Guid runId, ScpApplyOutcome outcome, int? failedOrder, string? reason, CancellationToken cancellationToken);
}
