namespace AccessControl.Domain.Enums.ControllerCommands;

/// <summary>Life of an outbox command: Pending → Sent → Succeeded / Failed (spec §3.3).</summary>
public enum ControllerCommandStatus
{
    /// <summary>Waiting for the Gateway (the controller may be offline).</summary>
    Pending = 1,

    /// <summary>Posted to the driver; waiting for the controller's command status.</summary>
    Sent = 2,

    /// <summary>The controller answered OK.</summary>
    Succeeded = 3,

    /// <summary>Rejected, unanswered, or not sent in time; <c>FailureReason</c> says why.</summary>
    Failed = 4,
}
