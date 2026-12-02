using AccessControl.Application.Features.ControllerCommands.DTOs;

namespace AccessControl.Application.Features.ControllerCommands.Interfaces;

/// <summary>
/// Gateway-only: moves outbox commands through Pending → Sent → Succeeded / Failed. The Gateway posts the SDK command
/// itself and reports back here; callers must not run two of these calls for the same command at once.
/// </summary>
public interface IControllerCommandDispatchService
{
    /// <summary>Fails pending commands older than the pending lifetime, then lists those whose controller is online.</summary>
    Task<IReadOnlyList<DispatchableCommandDto>> TakeDispatchableAsync(CancellationToken cancellationToken);

    Task MarkSentAsync(Guid commandId, int driverScpId, int driverTag, CancellationToken cancellationToken);

    Task FailAsync(Guid commandId, string reason, CancellationToken cancellationToken);

    /// <summary>The controller's command status for a command posted to <paramref name="driverScpId"/> with this tag.</summary>
    /// <returns>False when no Sent command matches.</returns>
    Task<bool> CompleteAsync(int driverScpId, int driverTag, bool succeeded, string? failureReason, CancellationToken cancellationToken);

    /// <summary>Fails Sent commands — of one driver ID (connection lost), or all of them (Gateway start).</summary>
    Task<int> FailSentAsync(int? driverScpId, string reason, CancellationToken cancellationToken);
}
