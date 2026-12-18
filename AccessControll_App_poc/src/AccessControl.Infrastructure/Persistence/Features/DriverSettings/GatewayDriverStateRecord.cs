namespace AccessControl.Infrastructure.Persistence.Features.DriverSettings;

/// <summary>
/// The settings the Gateway started the HID driver with (commands 11, 19, 12) and whether it still runs. One row;
/// persistence-only and written by the Gateway alone (no row version), read by the Web — like
/// <c>ScpConnectionStates</c>. The values come from <c>GatewayDriverSettings</c>
/// (saved on the Web).
/// </summary>
internal sealed class GatewayDriverStateRecord
{
    /// <summary>There is one Gateway per controller estate (spec §3.5 rule 9), so one row.</summary>
    public const int SingletonId = 1;

    public const int DriverVersionMaxLength = 20;
    public const int GatewayHostMaxLength = 255;
    public const int ChannelSecurityMaxLength = 100;
    public const int GatewayAddressesMaxLength = 500;

    public int Id { get; set; }
    public string DriverVersion { get; set; } = null!;
    public string GatewayHost { get; set; } = null!;

    /// <summary>IPv4 addresses of the Gateway machine, comma-separated; empty until a Gateway reports them.</summary>
    public string GatewayAddresses { get; set; } = string.Empty;
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset LastHeartbeatAtUtc { get; set; }
    public DateTimeOffset? StoppedAtUtc { get; set; }

    public int MaxChannels { get; set; }
    public int MaxControllers { get; set; }
    public int AssignmentFlags { get; set; }
    public int IpClientIdRangeLow { get; set; }
    public int IpClientIdRangeHigh { get; set; }
    public int ChannelId { get; set; }
    public int ChannelType { get; set; }
    public string ChannelSecurity { get; set; } = null!;
    public int Port { get; set; }
    public int ReplyTimeoutMilliseconds { get; set; }
    public int RetryIntervalMilliseconds { get; set; }
    public int IpServerChannelType { get; set; }

    /// <summary><c>GatewayDriverSettings.Version</c> the driver started with; null = a start before 2026-12-18.</summary>
    public int? AppliedSettingsVersion { get; set; }

    // The HID Aero SDK the Gateway runs (DriverSdkDto); null on rows written before it was reported.
    public const int SdkVersionMaxLength = 40;
    public const int SdkPathMaxLength = 400;
    public const int SdkProductVersionMaxLength = 200;

    public string? SdkVersion { get; set; }
    public string? SdkDriverPath { get; set; }
    public string? SdkDriverFileVersion { get; set; }
    public string? SdkDriverProductVersion { get; set; }
    public string? SdkWrapperPath { get; set; }
    public string? SdkWrapperFileVersion { get; set; }
    public string? SdkWrapperAssemblyVersion { get; set; }
}
