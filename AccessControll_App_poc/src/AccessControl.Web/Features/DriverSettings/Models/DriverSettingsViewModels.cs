using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Domain.Catalog;
using AccessControl.Web.Features.PendingScps.Models;

namespace AccessControl.Web.Features.DriverSettings.Models;

/// <param name="State">The Gateway's last report; <c>null</c> when it has never started against this database.</param>
/// <param name="Settings">The 11 / 19 / 12 values the Gateway uses at its next start.</param>
/// <param name="AvailableControllers">The Available controllers section.</param>
public sealed record DriverSettingsViewModel(
    DriverStateDto? State,
    DriverSettingsDto Settings,
    DateTimeOffset NowUtc,
    PendingScpListViewModel AvailableControllers)
{
    /// <summary>The values shown on the cards: as the driver started, else (never started) the saved or suggested ones.</summary>
    public DriverCommandValues Shown => State?.Started.Values ?? Settings.Values;

    /// <summary>Nobody saved this command yet; the Gateway does not start until all three are saved.</summary>
    public bool IsMissing(DriverStartCommand command) => !Settings.Saved.Includes(command);

    /// <summary>The saved values differ from the ones the driver started with; they apply at the next Gateway start.</summary>
    public bool IsWaiting(DriverStartCommand command) =>
        State is not null && !IsMissing(command) && Settings.Values.Differs(command, Shown);

    public bool AnyWaiting => Enum.GetValues<DriverStartCommand>().Any(IsWaiting);

    /// <summary>
    /// The limits that count now, as in <c>DriverLimitCheck</c>: those a running Gateway started with, else the saved ones;
    /// <c>null</c> before command 11 is saved.
    /// </summary>
    private DriverCommandValues? Limits =>
        RunState == DriverRunState.Running ? State!.Started.Values
        : IsMissing(DriverStartCommand.System) ? null
        : Settings.Values;

    /// <summary>Places needed against each limit of command 11; empty while there is no limit to compare with.</summary>
    public IReadOnlyList<DriverUsageLine> UsageLines
    {
        get
        {
            if (Limits is not { } limits)
            {
                return [];
            }

            var usage = Settings.Usage;
            var isSystemWaiting = IsWaiting(DriverStartCommand.System);
            return
            [
                new DriverUsageLine(
                    "Controllers", "nScps", usage.Controllers, limits.MaxControllers,
                    isSystemWaiting ? Settings.Values.MaxControllers : limits.MaxControllers,
                    $"{usage.Records} with a record, {usage.Pending} pending",
                    "Another controller may not be able to connect."),
                new DriverUsageLine(
                    "Channels", "nPorts", usage.Channels, limits.MaxChannels,
                    isSystemWaiting ? Settings.Values.MaxChannels : limits.MaxChannels,
                    $"{DriverUsage.ListenerChannels} listener, {usage.IpServerRecords} IP Server, {usage.IpServerPending} pending",
                    "Another IP Server controller cannot connect. IP Client controllers share the listener."),
            ];
        }
    }

    /// <summary>"11, 19 and 12": the commands still to save, in sending order.</summary>
    public string MissingCommands
    {
        get
        {
            var numbers = Settings.Saved.Missing.Select(command => ((int)command).ToString()).ToArray();
            return numbers.Length < 2 ? string.Concat(numbers) : $"{string.Join(", ", numbers[..^1])} and {numbers[^1]}";
        }
    }

    public static string ChannelTypeLabel(int channelType) =>
        DriverCommandValues.IpClientChannelTypes.Concat(DriverCommandValues.IpServerChannelTypes).FirstOrDefault(type => type.Value == channelType).Label ?? $"cType {channelType}";

    /// <summary>The page reloads itself at this interval, so the status follows the Gateway's heartbeat.</summary>
    public static readonly TimeSpan RefreshInterval = DriverStateDto.HeartbeatInterval;

    /// <summary>Faster while an IP Server controller is being read, until the first result (answer or no answer).</summary>
    public TimeSpan PageRefreshInterval =>
        AvailableControllers.Items.Any(item => item is { IsConnecting: true, LastConnectionError: null }) ? TimeSpan.FromSeconds(5) : RefreshInterval;

    public DriverRunState? RunState => State?.RunStateAt(NowUtc);

    /// <summary>The Gateway server's IPv4 addresses; empty until a Gateway with this version has reported them.</summary>
    public IReadOnlyList<string> GatewayAddresses =>
        State is null
            ? []
            : State.Started.GatewayAddresses.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>"just now", "40 s ago", "5 min ago", "3 h ago", "2 days ago".</summary>
    public string Ago(DateTimeOffset value)
    {
        var age = NowUtc - value;
        return age.TotalSeconds switch
        {
            < 5 => "just now",
            < 60 => $"{(int)age.TotalSeconds} s ago",
            < 3600 => $"{(int)age.TotalMinutes} min ago",
            < 86400 => $"{(int)age.TotalHours} h ago",
            _ => $"{(int)age.TotalDays} days ago",
        };
    }

    public static string Seconds(int milliseconds) =>
        milliseconds % 1000 == 0 ? $"{milliseconds / 1000} s" : $"{milliseconds / 1000.0:0.#} s";
}

/// <summary>One limit of command 11 and how much of it is needed.</summary>
/// <param name="Field">The HID field that holds the limit.</param>
/// <param name="NextLimit">The limit at the next Gateway start: the saved one when it is waiting, else the same.</param>
/// <param name="Breakdown">What <paramref name="Used"/> is made of.</param>
/// <param name="WhenFull">What no longer works when nothing is left.</param>
public sealed record DriverUsageLine(
    string Label, string Field, int Used, int Limit, int NextLimit, string Breakdown, string WhenFull)
{
    public DriverUsageLevel Level => DriverUsage.LevelOf(Used, Limit);

    /// <summary>0–100, for a bar: at least 1 as soon as a place is used, so a few of many still show.</summary>
    public int Percent => Used == 0 ? 0 : Math.Clamp(Used * 100 / Limit, 1, 100);

    /// <summary>What to do from 90 % on; <c>null</c> below that.</summary>
    public string? Warning => Level switch
    {
        DriverUsageLevel.Full => $"{Label}: {Used} of {Limit}, nothing is left. {WhenFull} {Advice}",
        DriverUsageLevel.NearLimit => $"{Label}: {Used} of {Limit}, almost full. {Advice}",
        _ => null,
    };

    private string Advice => NextLimit > Limit
        ? $"A higher limit ({NextLimit}) is saved: restart the Gateway to apply it."
        : Limit < DriverCommandValues.MaxLimit
            ? $"Raise {Field} in command 11 and restart the Gateway, or remove controllers you do not need."
            : $"{Limit} is the highest HID allows: remove controllers you do not need.";
}
