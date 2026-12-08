namespace AccessControl.Application.Features.DriverSettings.DTOs;

/// <summary>
/// The driver settings the Gateway started the HID driver with (commands 11, 19 and 12, spec §5.3). They live in the
/// Gateway's appsettings.json (section <c>Aero</c>); the Gateway reports them so the Web can show them.
/// </summary>
/// <param name="GatewayAddresses">
/// The Gateway machine's IPv4 addresses, comma-separated ("192.168.1.20, 10.0.0.5"); empty when none was found.
/// Command 12 has no local address field (only <c>cPort</c>), so the listener is assumed to accept on every one of them
/// (not stated by HID; bench). A controller's Host IP (Configuration Manager → Host Comm) must be one of these.
/// </param>
public sealed record DriverStartedDto(
    string DriverVersion,
    string GatewayHost,
    string GatewayAddresses,
    DateTimeOffset StartedAtUtc,
    int MaxControllers,
    int IpClientIdRangeLow,
    int IpClientIdRangeHigh,
    int ChannelId,
    int ChannelType,
    string ChannelSecurity,
    int Port,
    int ReplyTimeoutMilliseconds,
    int RetryIntervalMilliseconds,
    DriverSdkDto? Sdk = null);

/// <summary>
/// The HID Aero SDK the Gateway runs: one package, named after its driver version, holding the native driver and the
/// .NET wrapper (both copied from <c>lib/HIDAero/&lt;AeroSdkVersion&gt;/</c> at build). Read by the Gateway at driver start
/// from the files it loaded; every value is null on rows written before the Gateway reported it.
/// </summary>
/// <param name="SdkVersion">The <c>AeroSdkVersion</c> build setting the Gateway was built with.</param>
/// <param name="DriverProductVersion">The native driver's product version text (it also carries "DLL_AES_VER = …").</param>
public sealed record DriverSdkDto(
    string? SdkVersion,
    string? DriverPath,
    string? DriverFileVersion,
    string? DriverProductVersion,
    string? WrapperPath,
    string? WrapperFileVersion,
    string? WrapperAssemblyVersion);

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
