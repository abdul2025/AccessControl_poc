using AccessControl.Application.Features.ScpProvisioning.DTOs;
using AccessControl.Application.Features.ScpProvisioning.Interfaces;
using AccessControl.Application.Features.ScpProvisioning.Ports;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.ScpProvisioning;

public sealed class ScpProvisioningService(IScpProvisioningRepository repository, TimeProvider timeProvider) : IScpProvisioningService
{
    public Task<IReadOnlyList<UncompiledVersionDto>> ListUncompiledVersionsAsync(
        IReadOnlyCollection<Guid> excludedVersionIds,
        int maxCount,
        CancellationToken cancellationToken) =>
        repository.ListUncompiledVersionsAsync(excludedVersionIds, maxCount, cancellationToken);

    public async Task<Result> SaveCompiledCommandsAsync(
        Guid versionId,
        IReadOnlyList<CompiledCommandDto> commands,
        string commandHash,
        CancellationToken cancellationToken)
    {
        var version = await repository.GetVersionForUpdateAsync(versionId, cancellationToken);
        if (version is null)
        {
            return Result.Failure(ScpProvisioningErrors.VersionNotFound, ScpProvisioningErrors.VersionNotFoundMessage);
        }

        // A version's command list is what its marker hash describes; replacing it would break that link.
        if (version.IsCompiled)
        {
            return Result.Failure(ScpProvisioningErrors.AlreadyCompiled, ScpProvisioningErrors.AlreadyCompiledMessage);
        }

        version.RecordCompiled(commandHash, timeProvider.GetUtcNow());
        await repository.SaveCompiledAsync(version, commands, cancellationToken);
        return Result.Success();
    }

    public async Task<Result> SaveCompileErrorAsync(Guid versionId, string error, CancellationToken cancellationToken)
    {
        var version = await repository.GetVersionForUpdateAsync(versionId, cancellationToken);
        if (version is null)
        {
            return Result.Failure(ScpProvisioningErrors.VersionNotFound, ScpProvisioningErrors.VersionNotFoundMessage);
        }

        version.RecordCompileError(error);
        await repository.SaveAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<IdentifyResultDto> IdentifyAsync(int serialNumber, ControllerIdentity identity, CancellationToken cancellationToken)
    {
        if (await repository.FindScpBySerialAsync(serialNumber, cancellationToken) is { } match)
        {
            // Matched records are written after acceptance (RecordConnectedAsync): nothing slows down 1107.
            return match.ConnectionMode == ConnectionMode.IpClient
                ? new IdentifyResultDto(IdentifyOutcome.Matched, match)
                : new IdentifyResultDto(IdentifyOutcome.WrongConnectionMode, match);
        }

        var now = timeProvider.GetUtcNow();
        var pending = await repository.GetPendingBySerialAsync(serialNumber, cancellationToken);
        if (pending is null)
        {
            pending = PendingScp.Create(serialNumber, identity, now);
            repository.AddPending(pending);
        }
        else
        {
            pending.RecordSeen(identity, now);
        }

        await repository.SaveAsync(cancellationToken);
        return new IdentifyResultDto(pending.IsRejected ? IdentifyOutcome.Rejected : IdentifyOutcome.Unknown, Match: null);
    }

    public Task RecordConnectedAsync(Guid scpId, ControllerIdentity identity, CancellationToken cancellationToken) =>
        repository.RecordConnectedAsync(scpId, identity, timeProvider.GetUtcNow(), cancellationToken);

    public Task<bool> RecordOfflineAsync(int driverScpId, CancellationToken cancellationToken) =>
        repository.RecordOfflineAsync(driverScpId, timeProvider.GetUtcNow(), cancellationToken);

    public Task<int> CloseRunningApplyRunsAsync(CancellationToken cancellationToken) =>
        repository.CloseRunningApplyRunsAsync(
            "The Gateway stopped before the run finished; it starts again on the next connection.", timeProvider.GetUtcNow(), cancellationToken);

    public Task<ApplyTargetDto?> GetApplyTargetAsync(Guid scpId, CancellationToken cancellationToken) =>
        repository.GetApplyTargetAsync(scpId, cancellationToken);

    public Task<ApplyInputDto?> GetApplyInputAsync(Guid versionId, CancellationToken cancellationToken) =>
        repository.GetApplyInputAsync(versionId, cancellationToken);

    public Task<Guid> StartApplyRunAsync(Guid scpId, int version, CancellationToken cancellationToken) =>
        repository.StartApplyRunAsync(scpId, version, timeProvider.GetUtcNow(), cancellationToken);

    public Task RecordApplyStepAsync(Guid runId, ApplyStepDto step, CancellationToken cancellationToken) =>
        repository.AddApplyStepAsync(runId, step, cancellationToken);

    public Task FinishApplyRunAsync(Guid runId, ScpApplyOutcome outcome, int? failedOrder, string? reason, CancellationToken cancellationToken) =>
        repository.FinishApplyRunAsync(runId, outcome, failedOrder, reason, timeProvider.GetUtcNow(), cancellationToken);
}
