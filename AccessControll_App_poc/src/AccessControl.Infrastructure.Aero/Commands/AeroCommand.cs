namespace AccessControl.Infrastructure.Aero.Commands;

/// <summary>SDK commands used by the Gateway; the value is the SDK command number (SDK Specification).</summary>
public enum AeroCommand : short
{
    SystemLevelSpecification = 11,
    CreateChannel = 12,
    DeleteChannel = 14,
    DeleteScp = 15,
    IpClientIdAssignment = 19,

    // IP Server connections (spec §5.4; step 4e): the driver connects out to the controller.
    CreateScp = 1013,
    AttachScp = 207,
    DetachScp = 208,

    // Hardware configuration, sent in this order (SDK §5.15, Getting Started ch. 04).
    SioDriver = 108,
    Sio = 109,
    Input = 110,
    Output = 111,
    Reader = 112,
    MonitorPoint = 113,
    ControlPoint = 114,
    AccessControlReader = 115,

    // Access control configuration, after the hardware (spec §6.1; Getting Started ch. 05).
    CardFormatter = 1102,

    Shutdown = 203,
    DualPortControl = 211,
    TimeSet = 302,
    SetTransactionLogIndex = 303,
    AcrMode = 308,
    HostSimulatedCardRead = 331,
    HostSimulatedCardReadRaw = 342,
    SetScpId = 318,

    // Status requests (spec §8.3; step 4c live status).
    SioStatusRequest = 404,
    AcrStatusRequest = 407,

    AccessDatabaseSpecification = 1105,
    ScpDeviceSpecification = 1107,
    DaylightSavingTimeConfiguration = 1116,

    // Config marker in Remote Memory Storage and allocation check (spec §3.7 rule 3; milestone 4c).
    MemoryRead = 1851,
    RemoteMemoryWrite = 1852,
    StructureStatusRequest = 1853,
}

public static class AeroCommandExtensions
{
    /// <summary>"1107 ScpDeviceSpecification" — how commands appear in logs.</summary>
    public static string Describe(this AeroCommand command) => $"{(short)command} {command}";
}
