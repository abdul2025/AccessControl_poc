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
