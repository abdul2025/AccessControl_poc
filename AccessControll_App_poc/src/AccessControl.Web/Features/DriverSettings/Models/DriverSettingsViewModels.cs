using AccessControl.Application.Features.ControllerActivity.DTOs;
using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Web.Features.PendingScps.Models;

namespace AccessControl.Web.Features.DriverSettings.Models;

/// <param name="State">The Gateway's last report; <c>null</c> when it has never started against this database.</param>
/// <param name="AvailableControllers">The Available controllers section.</param>
/// <param name="LatestMessages">The newest rows of the activity log's driver messages (status replies left out).</param>
public sealed record DriverSettingsViewModel(
    DriverStateDto? State,
    DateTimeOffset NowUtc,
    PendingScpListViewModel AvailableControllers,
    IReadOnlyList<DriverMessageListItemDto> LatestMessages)
{
    public const int LatestMessageCount = 15;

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

    public int FallbackIdCount => State is null ? 0 : State.Started.IpClientIdRangeHigh - State.Started.IpClientIdRangeLow + 1;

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
