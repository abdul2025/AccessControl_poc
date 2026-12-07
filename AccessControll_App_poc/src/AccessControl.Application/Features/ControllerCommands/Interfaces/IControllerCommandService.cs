using AccessControl.Application.Features.ControllerCommands.DTOs;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.ControllerCommands.Interfaces;

/// <summary>Web: queue operational commands for a controller and show their outcome (spec §3.3 outbox).</summary>
public interface IControllerCommandService
{
    /// <summary>
    /// Queues "start linking" (or "abort linking") for an OSDP Secure Channel reader: 308 mode 29 / 30 on the ACR that
    /// reads it. Sent when the controller is online; fails if that does not happen within a few minutes.
    /// </summary>
    Task<Result> RequestReaderLinkingAsync(Guid scpId, Guid readerId, bool start, CancellationToken cancellationToken);

    /// <summary>The controller's latest reader linking requests.</summary>
    Task<IReadOnlyList<ControllerCommandDto>> ListRecentReaderLinkingAsync(Guid scpId, CancellationToken cancellationToken);

    /// <summary>
    /// The access points and card layouts a simulated read can use on this controller, from its applied configuration
    /// (docs/plans/simulate-card-read.md).
    /// </summary>
    Task<Result<SimulationOptionsDto>> GetSimulationOptionsAsync(Guid scpId, CancellationToken cancellationToken);

    /// <summary>
    /// Queues a host-simulated card read (342 raw bits or 331 decoded card) at one ACR. The controller handles it like a
    /// real read: a valid card unlocks the door.
    /// </summary>
    /// <returns>What will be sent, for the confirmation message.</returns>
    Task<Result<string>> RequestSimulatedCardReadAsync(Guid scpId, SimulateCardReadDto request, CancellationToken cancellationToken);

    /// <summary>The controller's latest simulated card reads.</summary>
    Task<IReadOnlyList<ControllerCommandDto>> ListRecentSimulatedReadsAsync(Guid scpId, CancellationToken cancellationToken);
}
