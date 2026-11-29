namespace AccessControl.Application.Features.DriverSettings.DTOs;

/// <summary>
/// The driver settings the Gateway started the HID driver with (commands 11, 19 and 12, spec §5.3). They live in the
/// Gateway's appsettings.json (section <c>Aero</c>); the Gateway reports them so the Web can show them.
/// </summary>
public sealed record DriverStartedDto(
    string DriverVersion,
    string GatewayHost,
    DateTimeOffset StartedAtUtc,
    int MaxControllers,
    int IpClientIdRangeLow,
    int IpClientIdRangeHigh,
    int ChannelId,
    int ChannelType,
    string ChannelSecurity,
    int Port,
    int ReplyTimeoutMilliseconds,
    int RetryIntervalMilliseconds);

/// <summary>What the Web knows about the Gateway's driver: the values of its last start and whether it still runs.</summary>
public sealed record DriverStateDto(DriverStartedDto Started, DateTimeOffset LastHeartbeatAtUtc, DateTimeOffset? StoppedAtUtc)
{
    /// <summary>How often a running Gateway refreshes <see cref="LastHeartbeatAtUtc"/>.</summary>
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(30);

    /// <summary>No heartbeat within this window = the Gateway stopped without saying so (killed, crashed, machine off).</summary>
    public static readonly TimeSpan RunningWindow = TimeSpan.FromSeconds(90);

    public DriverRunState RunStateAt(DateTimeOffset nowUtc) =>
        StoppedAtUtc is not null ? DriverRunState.Stopped
        : nowUtc - LastHeartbeatAtUtc <= RunningWindow ? DriverRunState.Running
        : DriverRunState.NotResponding;
}

public enum DriverRunState
{
    Running = 1,

    /// <summary>The Gateway shut down normally.</summary>
    Stopped = 2,

    /// <summary>No recent heartbeat and no normal shutdown recorded.</summary>
    NotResponding = 3,
}
