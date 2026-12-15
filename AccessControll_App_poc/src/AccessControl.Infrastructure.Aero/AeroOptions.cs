using System.ComponentModel.DataAnnotations;

namespace AccessControl.Infrastructure.Aero;

/// <summary>
/// Host-side driver settings (configuration section <c>Aero</c>). Defaults are the IP Client values in
/// docs/PROJECT_SPEC.md §5.3: one listening channel for every controller, TLS when the controller accepts it.
/// </summary>
public sealed class AeroOptions
{
    public const string SectionName = "Aero";

    /// <summary>Command 11 <c>nPorts</c>/<c>nScps</c>: maximum channels and controllers the driver allocates.</summary>
    [Range(1, 1024)]
    public int MaxControllers { get; set; } = 512;

    /// <summary>Command 12 <c>nChannelId</c> of the IP Client listening channel.</summary>
    [Range(1, short.MaxValue)]
    public int ChannelId { get; set; } = 44;

    /// <summary>
    /// Command 12 <c>cType</c> for an IP Client listener (SDK §5.3): 7 = TLS if the controller accepts it (POC),
    /// 263 = TLS required, 519 = certificate verification, 775 = TLS required + certificate verification,
    /// 1287 = mutual TLS. The IP Server values (4/260/516/772/1284) are not valid here.
    /// </summary>
    [AllowedValues(7, 263, 519, 775, 1287)]
    public int ChannelType { get; set; } = 7;

    /// <summary>
    /// TCP port the driver listens on for controllers. Command 12 <c>cPort</c> is a <c>short</c>, so values above
    /// 32767 would be sent as negative numbers; they are not allowed.
    /// </summary>
    [Range(1, short.MaxValue)]
    public int Port { get; set; } = 3001;

    /// <summary>Command 12 <c>timer1</c>: milliseconds to wait for a controller reply.</summary>
    [Range(500, 60000)]
    public int ReplyTimeoutMilliseconds { get; set; } = 3000;

    /// <summary>Command 12 <c>timer2</c>: milliseconds between TCP reconnect attempts.</summary>
    [Range(1000, 300000)]
    public int RetryIntervalMilliseconds { get; set; } = 10000;

    /// <summary>Optional driver debug log file; empty disables it.</summary>
    public string? DebugFilePath { get; set; }

    /// <summary>
    /// Command 19: the SCP IDs the driver gives an IP Client controller whose stored ID is already taken. Kept above
    /// every controller record's number (≤ <c>Scp.MaxScpNumber</c> = 9999) so an unknown controller never takes a
    /// record's number (spec §5.0 rule 4, open item 16). The range must hold more IDs than <see cref="MaxControllers"/>.
    /// </summary>
    [Range(10000, 16383)]
    public int IpClientIdRangeLow { get; set; } = 10000;

    /// <inheritdoc cref="IpClientIdRangeLow"/>
    [Range(10000, 16383)]
    public int IpClientIdRangeHigh { get; set; } = 10999;

    public bool IsIpClientIdRangeValid => IpClientIdRangeHigh - IpClientIdRangeLow + 1 > MaxControllers;

    /// <summary>
    /// Command 12 <c>cType</c> of each IP Server channel (SDK §5.3; step 4e): 4 = TLS if the controller offers it,
    /// 260 = TLS required, 516 = certificate verification, 772 = both, 1284 = mutual TLS. The IP Client values are not
    /// valid here.
    /// </summary>
    [AllowedValues(4, 260, 516, 772, 1284)]
    public int IpServerChannelType { get; set; } = 4;

    /// <summary>Command 12 <c>timer2</c> of an IP Server channel: how often the driver redials (SDK: 10000–20000 ms).</summary>
    [Range(1000, 300000)]
    public int IpServerRetryIntervalMilliseconds { get; set; } = 15000;

    /// <summary>Seconds to wait for a command status reply before a posted command is reported as unanswered.</summary>
    [Range(5, 300)]
    public int CommandStatusTimeoutSeconds { get; set; } = 30;
}
