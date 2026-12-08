namespace AccessControl.Domain.Enums.ControllerActivity;

/// <summary>
/// What a stored driver message is (docs/plans/step-9a-part1-controller-activity-log.md §3.2): every reply from the HID
/// driver that is not a transaction, plus what the Gateway itself notes about the driver and its controllers.
/// </summary>
public enum DriverMessageKind
{
    /// <summary>Controller connection up / down (reply type 2, CommStatus).</summary>
    Connection = 1,

    /// <summary>Controller identity: serial, firmware, MAC, clock … (reply type 4, IDReport).</summary>
    IdReport = 2,

    /// <summary>The Gateway's decision about a controller that called in: accepted, listed as available, rejected …</summary>
    Provisioning = 3,

    /// <summary>The controller's answer to a posted command: OK, or refused with its NAK reason (reply type 15).</summary>
    CommandStatus = 4,

    /// <summary>A command refused outside a command status (reply type 3).</summary>
    Nak = 5,

    /// <summary>A posted command that got no command status in time (noted by the Gateway).</summary>
    CommandUnanswered = 6,

    /// <summary>The controller's transaction buffer: oldest / last reported / last logged, reporting on or off (reply type 6).</summary>
    TransactionLogStatus = 7,

    /// <summary>Transaction serial numbers skipped between two transactions of one controller (noted by the Gateway).</summary>
    TransactionGap = 8,

    /// <summary>Answer to a status request: SIO (404) or ACR (407) status (reply types 9, 12).</summary>
    StatusReply = 9,

    /// <summary>Remote memory contents or structure allocations (replies 1851, 20) used to verify the configuration.</summary>
    MemoryData = 10,

    /// <summary>The HID driver started or stopped in the Gateway.</summary>
    DriverLifecycle = 11,

    /// <summary>Any other reply type, stored with its number, its wrapper name and its body.</summary>
    Other = 12,
}
