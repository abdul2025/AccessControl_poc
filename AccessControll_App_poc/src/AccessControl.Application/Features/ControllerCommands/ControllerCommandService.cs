using AccessControl.Application.Common.Interfaces;
using AccessControl.Application.Features.ControllerCommands.DTOs;
using AccessControl.Application.Features.ControllerCommands.Interfaces;
using AccessControl.Application.Features.ControllerCommands.Ports;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.ControllerCommands;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.ControllerCommands;

public sealed class ControllerCommandService(
    IControllerCommandRepository repository,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IControllerCommandService
{
    private const int RecentCount = 10;

    private static readonly ControllerCommandKind[] ReaderLinkingKinds =
        [ControllerCommandKind.StartReaderLinking, ControllerCommandKind.AbortReaderLinking];

    public async Task<Result> RequestReaderLinkingAsync(Guid scpId, Guid readerId, bool start, CancellationToken cancellationToken)
    {
        if (await repository.FindReaderLinkTargetAsync(scpId, readerId, cancellationToken) is not { } target)
        {
            return Result.Failure(ControllerCommandErrors.NotFound, ControllerCommandErrors.NotFoundMessage);
        }

        if (target.Interface != ReaderInterface.Osdp || !target.SecureChannel)
        {
            return Invalid("Only an OSDP reader with Secure Channel is linked. Turn Secure Channel on for this reader and publish first.");
        }

        if (target.AcrNumber is not { } acrNumber)
        {
            return Invalid("Linking runs on the access point that reads this reader. Add the reader to an access point and publish first.");
        }

        if (target.PublishedVersion is null)
        {
            return Invalid("Publish the configuration first: the controller must know the reader and its access point before it can link it.");
        }

        if (await repository.HasOpenCommandAsync(scpId, acrNumber, cancellationToken))
        {
            return Result.Failure(ControllerCommandErrors.AlreadyOpen, ControllerCommandErrors.AlreadyOpenMessage);
        }

        repository.Add(ControllerCommand.Request(
            scpId,
            start ? ControllerCommandKind.StartReaderLinking : ControllerCommandKind.AbortReaderLinking,
            acrNumber,
            target.ReaderName,
            timeProvider.GetUtcNow(),
            currentUser.UserId));
        await repository.SaveAsync(cancellationToken);
        return Result.Success();
    }

    public Task<IReadOnlyList<ControllerCommandDto>> ListRecentReaderLinkingAsync(Guid scpId, CancellationToken cancellationToken) =>
        repository.ListRecentAsync(scpId, ReaderLinkingKinds, RecentCount, cancellationToken);

    private static Result Invalid(string message) => Result.Failure(ControllerCommandErrors.Validation, message);
}
