namespace AccessControl.Domain.Catalog;

/// <summary>How close a driver limit of command 11 is to being used up.</summary>
public enum DriverUsageLevel
{
    Normal = 1,

    /// <summary>From <see cref="DriverUsage.WarningPercent"/> % of the limit.</summary>
    NearLimit = 2,

    /// <summary>Nothing is left: one more controller may not be able to connect.</summary>
    Full = 3,
}

/// <summary>
/// The places the HID driver needs out of the two limits of command 11 (SDK §3.2): <c>nScps</c> (controllers) and
/// <c>nPorts</c> (channels). IP Client and IP Server controllers share one driver, so they share both limits. This is
/// what must be kept free, counted from the database; it is not a live count from the driver.
/// </summary>
/// <param name="IpClientRecords">IP Client controller records, online or not: each needs its place when it calls in.</param>
/// <param name="IpServerRecords">IP Server controller records: the Gateway keeps a connection for each, even while it is offline.</param>
/// <param name="IpClientPending">
/// IP Client controllers without a record, pending or rejected, seen within <see cref="PendingSeenWindow"/>. They are not
/// accepted, but hold a place until the driver drops them (~15 s), and then call again.
/// </param>
/// <param name="IpServerPending">IP Server addresses the Gateway is contacting to read the ID report, even if nothing answers.</param>
public sealed record DriverUsage(int IpClientRecords, int IpServerRecords, int IpClientPending, int IpServerPending)
{
    public const int WarningPercent = 90;

    /// <summary>The IP Client listener: one channel, shared by every IP Client controller.</summary>
    public const int ListenerChannels = 1;

    /// <summary>
    /// How long a pending IP Client controller counts after it was last seen: long enough to bridge its calls, short
    /// enough to forget one that was unplugged.
    /// </summary>
    public static readonly TimeSpan PendingSeenWindow = TimeSpan.FromMinutes(5);

    public int Records => IpClientRecords + IpServerRecords;

    public int Pending => IpClientPending + IpServerPending;

    /// <summary>To compare with command 11 <c>nScps</c>.</summary>
    public int Controllers => Records + Pending;

    /// <summary>To compare with command 11 <c>nPorts</c>.</summary>
    public int Channels => ListenerChannels + IpServerRecords + IpServerPending;

    /// <summary>The first limit this usage does not fit in, or <c>null</c> when it fits in both.</summary>
    public string? FindExceededLimit(int maxChannels, int maxControllers)
    {
        if (Controllers > maxControllers)
        {
            return $"{Controllers} controllers are needed ({Records} with a record, {Pending} pending), but command 11 nScps allows {maxControllers}.";
        }

        if (Channels > maxChannels)
        {
            return $"{Channels} channels are needed ({ListenerChannels} listener, {IpServerRecords} IP Server, {IpServerPending} pending), but command 11 nPorts allows {maxChannels}.";
        }

        return null;
    }

    public static DriverUsageLevel LevelOf(int used, int limit) =>
        used >= limit ? DriverUsageLevel.Full
        : used * 100 >= limit * WarningPercent ? DriverUsageLevel.NearLimit
        : DriverUsageLevel.Normal;
}
