namespace AccessControl.Domain.Catalog;

/// <summary>The HID driver start commands a user fills in on the Web's Gateway driver page (spec §5.3).</summary>
public enum DriverStartCommand
{
    /// <summary>11 System Level Specification.</summary>
    System = 11,

    /// <summary>12 Create Channel.</summary>
    CreateChannel = 12,

    /// <summary>19 Set IP Client ID Assignment.</summary>
    IdAssignment = 19,
}

/// <summary>
/// The changeable values of the HID driver start commands the Gateway sends with <c>scpCfgCmndEx</c> (spec §5.3; SDK
/// §3.2, §14.11, §5.3): <b>11</b> System Level Specification, <b>19</b> IP Client ID Assignment and <b>12</b> Create
/// Channel. One set per driver run. The fields HID fixes are in <see cref="DriverCommandFixedValues"/>.
/// </summary>
/// <param name="MaxChannels">11 <c>nPorts</c>.</param>
/// <param name="MaxControllers">11 <c>nScps</c>.</param>
/// <param name="AssignmentFlags">19 <c>assignmentFlags</c>: <see cref="FlagDecrement"/> and <see cref="FlagNoReuse"/>.</param>
/// <param name="IpClientIdRangeLow">19 <c>lowScpID</c>.</param>
/// <param name="IpClientIdRangeHigh">19 <c>highScpID</c>.</param>
/// <param name="ChannelId">12 <c>nChannelId</c> of the IP Client listener.</param>
/// <param name="ChannelType">12 <c>cType</c> of the IP Client listener.</param>
/// <param name="Port">12 <c>cPort</c> of the IP Client listener.</param>
/// <param name="ReplyTimeoutMilliseconds">12 <c>timer1</c>, of the listener and of every IP Server channel.</param>
/// <param name="RetryIntervalMilliseconds">12 <c>timer2</c>: HID uses it only for IP Server channels.</param>
/// <param name="IpServerChannelType">12 <c>cType</c> of every IP Server channel.</param>
public sealed record DriverCommandValues(
    int MaxChannels,
    int MaxControllers,
    int AssignmentFlags,
    int IpClientIdRangeLow,
    int IpClientIdRangeHigh,
    int ChannelId,
    int ChannelType,
    int Port,
    int ReplyTimeoutMilliseconds,
    int RetryIntervalMilliseconds,
    int IpServerChannelType)
{
    /// <summary>11 <c>nPorts</c> and <c>nScps</c> (SDK §3.2).</summary>
    public const int MinLimit = 1;
    public const int MaxLimit = 1024;

    /// <summary>19 bit 0: count down from the top of the range.</summary>
    public const int FlagDecrement = 1;

    /// <summary>19 bit 1: do not hand out an ID again until the whole range was used.</summary>
    public const int FlagNoReuse = 2;

    /// <summary>
    /// 19 range: above every controller record's number (≤ 9999) so a controller that calls in never takes a record's
    /// number (spec §5.0 rule 4, open item 16; HID itself allows 1 and up); 16383 is the highest ID (SDK §14.11).
    /// </summary>
    public const int MinIpClientId = 10000;
    public const int MaxIpClientId = 16383;

    /// <summary>
    /// 12 <c>nChannelId</c>: HID gives no range, so only the wrapper's <c>short</c> limits it. It is a name, not an index:
    /// <c>nPorts</c> limits how many channels exist, not their numbers (driver 4.7.1.41 tested 2026-12-19: <c>nPorts</c> 4
    /// accepts channels 0, 44 and 32767).
    /// </summary>
    public const int MinChannelId = 0;
    public const int MaxChannelId = short.MaxValue;

    /// <summary>12 <c>cPort</c> is a <c>short</c> in the wrapper.</summary>
    public const int MinPort = 1;
    public const int MaxPort = short.MaxValue;

    /// <summary>12 <c>timer1</c>: SDK §5.3 gives 3000 ms for TCP/IP, 600–800 ms only when retries are configured.</summary>
    public const int MinReplyTimeoutMilliseconds = 500;
    public const int MaxReplyTimeoutMilliseconds = 60000;

    /// <summary>12 <c>timer2</c>: SDK §5.3 recommends 10000–20000 ms.</summary>
    public const int MinRetryIntervalMilliseconds = 1000;
    public const int MaxRetryIntervalMilliseconds = 300000;

    /// <summary>12 <c>cType</c> values of an IP Client listener (SDK §5.3), with their meaning.</summary>
    public static readonly IReadOnlyList<(int Value, string Label)> IpClientChannelTypes =
    [
        (7, "TLS if the controller accepts it, else unencrypted"),
        (263, "TLS required"),
        (519, "Certificate verification"),
        (775, "TLS required + certificate verification"),
        (1287, "Mutual TLS"),
    ];

    /// <summary>12 <c>cType</c> values of an IP Server channel (SDK §5.3), with their meaning.</summary>
    public static readonly IReadOnlyList<(int Value, string Label)> IpServerChannelTypes =
    [
        (4, "TLS if the controller accepts it, else unencrypted"),
        (260, "TLS required"),
        (516, "Certificate verification"),
        (772, "TLS required + certificate verification"),
        (1284, "Mutual TLS"),
    ];

    /// <summary>The POC values of spec §5.3. Only a suggestion in the forms: the Gateway never starts with them unsaved.</summary>
    public static DriverCommandValues Suggested { get; } = new(512, 512, 0, 10000, 10999, 44, 7, 3001, 3000, 10000, 4);

    public int IpClientIdCount => IpClientIdRangeHigh - IpClientIdRangeLow + 1;

    /// <summary>The first rule the values break, or <c>null</c> when the driver can be started with them.</summary>
    public string? Validate()
    {
        if (MaxChannels is < MinLimit or > MaxLimit)
        {
            return $"Command 11: nPorts (channels) must be {MinLimit}–{MaxLimit}.";
        }

        if (MaxControllers is < MinLimit or > MaxLimit)
        {
            return $"Command 11: nScps (controllers) must be {MinLimit}–{MaxLimit}.";
        }

        if ((AssignmentFlags & ~(FlagDecrement | FlagNoReuse)) != 0)
        {
            return "Command 19: assignmentFlags may only contain Decrement (1) and No re-use (2).";
        }

        if (IpClientIdRangeLow is < MinIpClientId or > MaxIpClientId || IpClientIdRangeHigh is < MinIpClientId or > MaxIpClientId)
        {
            return $"Command 19: lowScpID and highScpID must be {MinIpClientId}–{MaxIpClientId}.";
        }

        if (IpClientIdRangeLow > IpClientIdRangeHigh)
        {
            return "Command 19: lowScpID must not be above highScpID.";
        }

        if (IpClientIdCount <= MaxControllers)
        {
            return $"The command 19 range holds {IpClientIdCount} IDs, but it must hold more than the {MaxControllers} controllers (nScps) of command 11. Widen the range in command 19 or lower nScps in command 11.";
        }

        if (ChannelId is < MinChannelId or > MaxChannelId)
        {
            return $"Command 12: nChannelId must be {MinChannelId}–{MaxChannelId}.";
        }

        if (IpClientChannelTypes.All(type => type.Value != ChannelType))
        {
            return $"Command 12: cType {ChannelType} is not an IP Client value ({Values(IpClientChannelTypes)}).";
        }

        if (IpServerChannelTypes.All(type => type.Value != IpServerChannelType))
        {
            return $"Command 12: cType {IpServerChannelType} is not an IP Server value ({Values(IpServerChannelTypes)}).";
        }

        if (Port is < MinPort or > MaxPort)
        {
            return $"Command 12: cPort must be {MinPort}–{MaxPort}.";
        }

        if (ReplyTimeoutMilliseconds is < MinReplyTimeoutMilliseconds or > MaxReplyTimeoutMilliseconds)
        {
            return $"Command 12: timer1 must be {MinReplyTimeoutMilliseconds}–{MaxReplyTimeoutMilliseconds} ms.";
        }

        if (RetryIntervalMilliseconds is < MinRetryIntervalMilliseconds or > MaxRetryIntervalMilliseconds)
        {
            return $"Command 12: timer2 must be {MinRetryIntervalMilliseconds}–{MaxRetryIntervalMilliseconds} ms.";
        }

        return null;
    }

    /// <summary>Whether <paramref name="command"/> would be sent with other values than <paramref name="other"/>'s.</summary>
    public bool Differs(DriverStartCommand command, DriverCommandValues other) => command switch
    {
        DriverStartCommand.System => MaxChannels != other.MaxChannels || MaxControllers != other.MaxControllers,
        DriverStartCommand.IdAssignment => AssignmentFlags != other.AssignmentFlags
            || IpClientIdRangeLow != other.IpClientIdRangeLow || IpClientIdRangeHigh != other.IpClientIdRangeHigh,
        _ => ChannelId != other.ChannelId || ChannelType != other.ChannelType || Port != other.Port
            || ReplyTimeoutMilliseconds != other.ReplyTimeoutMilliseconds
            || RetryIntervalMilliseconds != other.RetryIntervalMilliseconds
            || IpServerChannelType != other.IpServerChannelType,
    };

    private static string Values(IEnumerable<(int Value, string Label)> types) => string.Join(", ", types.Select(type => type.Value));
}

/// <summary>
/// The fields of 11 / 19 / 12 a user cannot change, with the value HID prescribes (SDK §3.2, §5.3) or this project
/// decided. Used by the Gateway to fill the structures and by the Web to show them locked, so both always agree.
/// </summary>
public static class DriverCommandFixedValues
{
    /// <summary>11 <c>nTimezones</c> and <c>nHolidays</c>: not used, set to 0.</summary>
    public const short Timezones = 0;
    public const short Holidays = 0;

    /// <summary>11 <c>bDirectMode</c>: not used, set to 1.</summary>
    public const short DirectMode = 1;

    /// <summary>11 <c>debug_rq</c>: factory use only, set to 0.</summary>
    public const short DebugRequest = 0;

    /// <summary>12 <c>cPort</c> of an IP Server channel: HID defines it for IP Client only; its example sends 0.</summary>
    public const short IpServerPort = 0;

    /// <summary>12 <c>baud_rate</c> and <c>cRTSMode</c>: not used, set to 0.</summary>
    public const short BaudRate = 0;
    public const short RtsMode = 0;
}
