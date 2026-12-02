using AccessControl.Application.Features.PendingScps.DTOs;
using AccessControl.Application.Features.PendingScps.Interfaces;
using AccessControl.Application.Features.PendingScps.Ports;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.PendingScps;

public sealed class PendingScpService(IPendingScpRepository repository) : IPendingScpService
{
    public async Task<Result<IReadOnlyList<PendingScpDto>>> ListAsync(PendingScpView view, CancellationToken cancellationToken) =>
        Result<IReadOnlyList<PendingScpDto>>.Success(await repository.ListAsync(view, cancellationToken));

    public async Task<Result<PendingScpCountsDto>> CountAsync(CancellationToken cancellationToken) =>
        Result<PendingScpCountsDto>.Success(await repository.CountAsync(cancellationToken));

    public async Task<Result<PendingScpDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(id, cancellationToken) is { } pending
            ? Result<PendingScpDto>.Success(pending)
            : Result<PendingScpDto>.Failure(PendingScpErrors.NotFound, PendingScpErrors.NotFoundMessage);

    public async Task<Result<IReadOnlyList<LinkCandidateDto>>> ListLinkCandidatesAsync(CancellationToken cancellationToken) =>
        Result<IReadOnlyList<LinkCandidateDto>>.Success(await repository.ListLinkCandidatesAsync(cancellationToken));

    public async Task<Result<Guid>> LinkAsync(Guid id, Guid scpId, CancellationToken cancellationToken)
    {
        var pending = await repository.GetByIdAsync(id, cancellationToken);
        if (pending is null)
        {
            return Result<Guid>.Failure(PendingScpErrors.NotFound, PendingScpErrors.NotFoundMessage);
        }

        if (pending.LinkedScp is not null)
        {
            return Result<Guid>.Failure(PendingScpErrors.AlreadyLinked, PendingScpErrors.AlreadyLinkedMessage);
        }

        var scp = await repository.GetScpForLinkAsync(scpId, cancellationToken);
        if (scp is null)
        {
            return Result<Guid>.Failure(PendingScpErrors.ScpNotFound, PendingScpErrors.ScpNotFoundMessage);
        }

        var linked = scp.LinkSerial(pending.SerialNumber);
        if (linked.IsFailure)
        {
            return Result<Guid>.Failure(linked.ErrorCode!, linked.ErrorMessage!);
        }

        // From the controller's next call-in the Gateway recognises the serial: it accepts the controller and, when
        // the SCP ID stored in it differs from the record, programs the record's number with command 318.
        var saved = await repository.SaveAsync(cancellationToken);
        return saved.IsSuccess ? Result<Guid>.Success(scp.Id) : Result<Guid>.Failure(saved.ErrorCode!, saved.ErrorMessage!);
    }

    public Task<Result> RejectAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(id, pending => pending.Reject(), cancellationToken);

    public Task<Result> RestoreAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(id, pending => pending.Restore(), cancellationToken);

    private async Task<Result> ChangeAsync(Guid id, Func<Domain.Entities.PendingScp, Result> change, CancellationToken cancellationToken)
    {
        var pending = await repository.GetForUpdateAsync(id, cancellationToken);
        if (pending is null)
        {
            return Result.Failure(PendingScpErrors.NotFound, PendingScpErrors.NotFoundMessage);
        }

        // The list hides Reject / Restore for linked controllers; a stale page must not change one either, or it would
        // reappear as Rejected if its controller record is deleted later.
        if (await repository.IsLinkedAsync(pending.SerialNumber, cancellationToken))
        {
            return Result.Failure(PendingScpErrors.AlreadyLinked, PendingScpErrors.AlreadyLinkedMessage);
        }

        var changed = change(pending);
        return changed.IsFailure ? changed : await repository.SaveAsync(cancellationToken);
    }
}
