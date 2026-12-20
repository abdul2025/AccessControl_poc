using AccessControl.Application.Features.DriverSettings;
using AccessControl.Application.Features.PendingScps.DTOs;
using AccessControl.Application.Features.PendingScps.Interfaces;
using AccessControl.Application.Features.PendingScps.Ports;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.PendingScps;

public sealed class PendingScpService(
    IPendingScpRepository repository,
    DriverLimitCheck driverLimits,
    TimeProvider timeProvider) : IPendingScpService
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

        if (pending.IsIpServer || pending.SerialNumber is not { } serialNumber)
        {
            return Result<Guid>.Failure(PendingScpErrors.IpServerNotLinkable, PendingScpErrors.IpServerNotLinkableMessage);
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

        var linked = scp.LinkSerial(serialNumber);
        if (linked.IsFailure)
        {
            return Result<Guid>.Failure(linked.ErrorCode!, linked.ErrorMessage!);
        }

        // From the controller's next call-in the Gateway recognises the serial: it accepts the controller and, when
        // the SCP ID stored in it differs from the record, programs the record's number with command 318.
        var saved = await repository.SaveAsync(cancellationToken);
        return saved.IsSuccess ? Result<Guid>.Success(scp.Id) : Result<Guid>.Failure(saved.ErrorCode!, saved.ErrorMessage!);
    }

    public async Task<Result<Guid>> ConnectIpServerAsync(string? ipAddress, int? port, CancellationToken cancellationToken)
    {
        var created = Domain.Entities.PendingScp.CreateIpServer(ipAddress, port, timeProvider.GetUtcNow());
        if (created.IsFailure)
        {
            return Result<Guid>.Failure(created.ErrorCode!, created.ErrorMessage!);
        }

        var pending = created.Value!;
        if (await repository.FindIpServerScpAsync(pending.IpAddress!, pending.Port!.Value, cancellationToken) is { } scp)
        {
            return Result<Guid>.Failure(PendingScpErrors.AddressInUse,
                $"The Gateway already connects to this address for SCP {scp.ScpNumber} — {scp.Name}.");
        }

        if (await repository.IsAddressListedAsync(pending.IpAddress!, pending.Port.Value, cancellationToken))
        {
            return Result<Guid>.Failure(PendingScpErrors.AddressInUse, PendingScpErrors.AddressInListMessage);
        }

        var place = await CheckPlaceAsync(cancellationToken);
        if (place.IsFailure)
        {
            return Result<Guid>.Failure(place.ErrorCode!, place.ErrorMessage!);
        }

        repository.Add(pending);
        var saved = await repository.SaveAsync(cancellationToken);
        return saved.IsSuccess ? Result<Guid>.Success(pending.Id) : Result<Guid>.Failure(saved.ErrorCode!, saved.ErrorMessage!);
    }

    public Task<Result> ReconnectAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(id, async pending =>
        {
            // Already connecting: it has its place. An IP Client controller is refused by Reconnect itself.
            if (pending is { ConnectionMode: ConnectionMode.IpServer, IsConnecting: false })
            {
                var place = await CheckPlaceAsync(cancellationToken);
                if (place.IsFailure)
                {
                    return place;
                }
            }

            return pending.Reconnect();
        }, cancellationToken);

    public Task<Result> RemoveAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(id, pending =>
        {
            if (pending.ConnectionMode != ConnectionMode.IpServer)
            {
                return Result.Failure(PendingScpErrors.IpServerOnly, PendingScpErrors.IpServerOnlyMessage);
            }

            repository.Remove(pending);
            return Result.Success();
        }, cancellationToken);

    public Task<Result> RejectAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(id, pending => pending.Reject(), cancellationToken);

    public Task<Result> RestoreAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(id, pending => pending.Restore(), cancellationToken);

    /// <summary>The Gateway holds a controller place and a channel while it contacts an IP Server address, even if nothing answers.</summary>
    private async Task<Result> CheckPlaceAsync(CancellationToken cancellationToken)
    {
        var exceeded = await driverLimits.FindExceededLimitAsync(usage => usage with { IpServerPending = usage.IpServerPending + 1 }, cancellationToken);
        return exceeded is null
            ? Result.Success()
            : Result.Failure(PendingScpErrors.DriverLimitReached, PendingScpErrors.DriverLimitReachedMessage(exceeded));
    }

    private Task<Result> ChangeAsync(Guid id, Func<Domain.Entities.PendingScp, Result> change, CancellationToken cancellationToken) =>
        ChangeAsync(id, pending => Task.FromResult(change(pending)), cancellationToken);

    private async Task<Result> ChangeAsync(Guid id, Func<Domain.Entities.PendingScp, Task<Result>> change, CancellationToken cancellationToken)
    {
        var pending = await repository.GetForUpdateAsync(id, cancellationToken);
        if (pending is null)
        {
            return Result.Failure(PendingScpErrors.NotFound, PendingScpErrors.NotFoundMessage);
        }

        // The list hides these actions for linked controllers; a stale page must not change one either, or it would
        // reappear as Rejected if its controller record is deleted later.
        if (pending.SerialNumber is { } serialNumber && await repository.IsLinkedAsync(serialNumber, cancellationToken))
        {
            return Result.Failure(PendingScpErrors.AlreadyLinked, PendingScpErrors.AlreadyLinkedMessage);
        }

        var changed = await change(pending);
        return changed.IsFailure ? changed : await repository.SaveAsync(cancellationToken);
    }
}
