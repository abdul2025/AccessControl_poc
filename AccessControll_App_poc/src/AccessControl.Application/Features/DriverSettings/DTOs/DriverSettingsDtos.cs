using AccessControl.Domain.Catalog;

namespace AccessControl.Application.Features.DriverSettings.DTOs;

/// <summary>
/// The driver settings the Gateway started the HID driver with (commands 11, 19 and 12, spec §5.3): the values saved on
/// the Web's Gateway driver page. The Gateway reports them so the Web can show them.
/// </summary>
/// <param name="AppliedSettingsVersion">
/// The <see cref="Domain.Entities.DriverSettings.Version"/> the driver was started with; <c>null</c> on a start before 2026-12-18.
/// </param>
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
    DriverCommandValues Values,
    string ChannelSecurity,
    DriverSdkDto? Sdk = null,
    int? AppliedSettingsVersion = null);

/// <summary>Which of the three start commands a user has saved. The Gateway starts only when all of them are.</summary>
public sealed record DriverCommandsSavedDto(bool System, bool IdAssignment, bool Channel)
{
    public static readonly DriverCommandsSavedDto None = new(false, false, false);

    /// <summary>In the order the Gateway sends them.</summary>
    public IReadOnlyList<DriverStartCommand> Missing =>
    [
        .. System ? Array.Empty<DriverStartCommand>() : [DriverStartCommand.System],
        .. IdAssignment ? Array.Empty<DriverStartCommand>() : [DriverStartCommand.IdAssignment],
        .. Channel ? Array.Empty<DriverStartCommand>() : [DriverStartCommand.CreateChannel],
    ];

    public bool IsComplete => Missing.Count == 0;

    public bool Includes(DriverStartCommand command) => !Missing.Contains(command);
}

/// <summary>The 11 / 19 / 12 values the Web edits: the saved row; suggested values for what is not saved yet.</summary>
/// <param name="Version">The saved row's version; <c>null</c> while no row exists.</param>
/// <param name="RowVersion">Concurrency token of the saved row; <c>null</c> while no row exists.</param>
/// <param name="ControllerRecordCount">Controller records in the database, to compare with command 11 <c>nScps</c>.</param>
public sealed record DriverSettingsDto(
    DriverCommandValues Values,
    DriverCommandsSavedDto Saved,
    int? Version,
    DateTimeOffset? UpdatedAtUtc,
    string? UpdatedBy,
    byte[]? RowVersion,
    int ControllerRecordCount);

/// <summary>Gateway: the saved values to start the driver with, and their version.</summary>
public sealed record DriverStartValuesDto(DriverCommandValues Values, int Version);

/// <summary>Command 11 fields a user can change.</summary>
public sealed record DriverSystemDto(int MaxChannels, int MaxControllers);

/// <summary>Command 19 fields a user can change.</summary>
public sealed record DriverIdAssignmentDto(int AssignmentFlags, int RangeLow, int RangeHigh);

/// <summary>Command 12 fields a user can change: the IP Client listener, and the IP Server channels.</summary>
public sealed record DriverChannelDto(
    int ChannelId, int ChannelType, int Port, int ReplyTimeoutMilliseconds, int RetryIntervalMilliseconds, int IpServerChannelType);

/// <summary>Repository answer for the saved row.</summary>
public sealed record SavedDriverSettingsDto(
    DriverCommandValues Values,
    DriverCommandsSavedDto Saved,
    int Version,
    DateTimeOffset CreatedAtUtc,
    string? CreatedBy,
    DateTimeOffset? UpdatedAtUtc,
    string? UpdatedBy,
    byte[] RowVersion);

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
