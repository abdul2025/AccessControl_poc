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
}
