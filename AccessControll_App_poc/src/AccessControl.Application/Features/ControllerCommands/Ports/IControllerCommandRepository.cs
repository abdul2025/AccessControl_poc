using AccessControl.Application.Features.ControllerCommands.DTOs;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.ControllerCommands;

namespace AccessControl.Application.Features.ControllerCommands.Ports;

public interface IControllerCommandRepository
{
    /// <returns><c>null</c> when the controller or the reader does not exist.</returns>
    Task<ReaderLinkTargetDto?> FindReaderLinkTargetAsync(Guid scpId, Guid readerId, CancellationToken cancellationToken);

    /// <returns><c>null</c> when the controller does not exist.</returns>
    Task<SimulationTargetDto?> FindSimulationTargetAsync(Guid scpId, CancellationToken cancellationToken);

    /// <summary>A command of this controller for this ACR is still Pending or Sent.</summary>
    Task<bool> HasOpenCommandAsync(Guid scpId, short acrNumber, CancellationToken cancellationToken);

    /// <summary>The controller's latest commands of the given kinds, newest first.</summary>
    Task<IReadOnlyList<ControllerCommandDto>> ListRecentAsync(
        Guid scpId,
        IReadOnlyCollection<ControllerCommandKind> kinds,
        int maxCount,
        CancellationToken cancellationToken);

    /// <summary>Pending commands, each with the driver ID of its controller when that controller is accepted and online.</summary>
    Task<IReadOnlyList<(ControllerCommand Command, int? DriverScpId)>> ListPendingAsync(CancellationToken cancellationToken);

    Task<ControllerCommand?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Sent commands, optionally only those posted to one driver ID.</summary>
    Task<IReadOnlyList<ControllerCommand>> ListSentAsync(int? driverScpId, CancellationToken cancellationToken);

    /// <summary>The Sent command posted to this driver ID with this tag.</summary>
    Task<ControllerCommand?> FindSentAsync(int driverScpId, int driverTag, CancellationToken cancellationToken);

    void Add(ControllerCommand command);

    Task SaveAsync(CancellationToken cancellationToken);
}
