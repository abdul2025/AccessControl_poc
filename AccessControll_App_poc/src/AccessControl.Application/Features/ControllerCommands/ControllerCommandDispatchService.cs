using AccessControl.Application.Features.ControllerCommands.DTOs;
using AccessControl.Application.Features.ControllerCommands.Interfaces;
using AccessControl.Application.Features.ControllerCommands.Ports;
using AccessControl.Domain.Entities;

namespace AccessControl.Application.Features.ControllerCommands;

public sealed class ControllerCommandDispatchService(
    IControllerCommandRepository repository,
    TimeProvider timeProvider) : IControllerCommandDispatchService
{
    public async Task<IReadOnlyList<DispatchableCommandDto>> TakeDispatchableAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var pending = await repository.ListPendingAsync(cancellationToken);
        var dispatchable = new List<DispatchableCommandDto>();
        var expired = false;

        foreach (var (command, driverScpId) in pending)
        {
            if (now - command.RequestedAtUtc > ControllerCommand.PendingLifetime)
            {
                command.Fail($"Not sent: the controller was not online within {ControllerCommand.PendingLifetime.TotalMinutes:0} minutes.", now);
                expired = true;
            }
            else if (driverScpId is { } online)
            {
                dispatchable.Add(new DispatchableCommandDto(command.Id, online, command.Kind, command.AcrNumber, command.TargetName, command.SimulatedCard));
            }
        }

        if (expired)
        {
            await repository.SaveAsync(cancellationToken);
        }

        return dispatchable;
    }

    public async Task MarkSentAsync(Guid commandId, int driverScpId, int driverTag, CancellationToken cancellationToken)
    {
        if (await repository.GetForUpdateAsync(commandId, cancellationToken) is { IsOpen: true } command)
        {
            command.MarkSent(driverScpId, driverTag, timeProvider.GetUtcNow());
            await repository.SaveAsync(cancellationToken);
        }
    }

    public async Task FailAsync(Guid commandId, string reason, CancellationToken cancellationToken)
    {
        if (await repository.GetForUpdateAsync(commandId, cancellationToken) is { IsOpen: true } command)
        {
            command.Fail(reason, timeProvider.GetUtcNow());
            await repository.SaveAsync(cancellationToken);
        }
    }

    public async Task<bool> CompleteAsync(int driverScpId, int driverTag, bool succeeded, string? failureReason, CancellationToken cancellationToken)
    {
        if (await repository.FindSentAsync(driverScpId, driverTag, cancellationToken) is not { } command)
        {
            return false;
        }

        var now = timeProvider.GetUtcNow();
        if (succeeded)
        {
            command.Succeed(now);
        }
        else
        {
            command.Fail(failureReason ?? "The controller rejected the command.", now);
        }

        await repository.SaveAsync(cancellationToken);
        return true;
    }

    public async Task<int> FailSentAsync(int? driverScpId, string reason, CancellationToken cancellationToken)
    {
        var sent = await repository.ListSentAsync(driverScpId, cancellationToken);
        if (sent.Count == 0)
        {
            return 0;
        }

        var now = timeProvider.GetUtcNow();
        foreach (var command in sent)
        {
            command.Fail(reason, now);
        }

        await repository.SaveAsync(cancellationToken);
        return sent.Count;
    }
}
