using System.Globalization;
using AccessControl.Application.Features.PendingScps.DTOs;

namespace AccessControl.Web.Features.PendingScps.Models;

/// <summary>Something in the ID report to look at before creating or linking the controller.</summary>
public sealed record ControllerAttention(string Label, string Detail);

/// <summary>The status badge of a waiting (not linked, not rejected) controller: text, CSS modifier and hover text.</summary>
public sealed record ControllerCallStatus(string Label, string Modifier, string Title);

/// <summary>
/// Text for the ID report values shown in an available controller's detail row (SDK §11.13.1; DIP meanings from the
/// X1100 / X1100C install guides PLT-04233 and PLT-08293, step 6).
/// </summary>
public static class ControllerReportDisplay
{
    private const int SwitchCount = 4;

    /// <summary>A clock this far off is worth setting (command 302 sets it once the controller is accepted).</summary>
    private static readonly TimeSpan ClockAttention = TimeSpan.FromMinutes(1);

    /// <summary>What needs a look, in the order it matters; empty when the report is clean or not recorded yet.</summary>
    public static IReadOnlyList<ControllerAttention> Attention(PendingScpDto item)
    {
        if (!item.HasReportDetails)
        {
            return [];
        }

        var notes = new List<ControllerAttention>();
        switch (item.DipSwitchesAtPowerUp & 0b0111)
        {
            case 0b001:
                notes.Add(new("Default login", "DIP switch 1 is ON: the admin / password login is enabled."));
                break;
            case 0b010:
                notes.Add(new("Factory defaults", "DIP switch 2 is ON: a downloaded configuration is not saved to flash."));
                break;
            case 0b011:
                notes.Add(new("Bulk erase", "DIP switches 1 and 2 are ON: bulk erase prompt at power-up."));
                break;
            case not 0:
                notes.Add(new("DIP 3 ON", "DIP switch 3 is ON: an unassigned setting."));
                break;
        }

        if (item.DipSwitchesCurrent != item.DipSwitchesAtPowerUp)
        {
            notes.Add(new("DIP changed", "The DIP switches changed since power-up."));
        }

        if (item.CardsStored > 0)
        {
            notes.Add(new("Holds cards", $"It already stores {item.CardsStored:N0} cards."));
        }

        if (TimeSpan.FromSeconds(Math.Abs(item.ClockOffsetSeconds)) >= ClockAttention)
        {
            notes.Add(new("Clock off", $"Its clock is {ClockOffset(item.ClockOffsetSeconds)}."));
        }

        return notes;
    }

    /// <summary>Within this, a controller that stopped calling was probably just unplugged or restarted.</summary>
    private static readonly TimeSpan RecentlyStopped = TimeSpan.FromMinutes(10);

    /// <summary>
    /// A waiting controller calls back every few seconds (the driver drops it after ~15 s), so a gap longer than
    /// <see cref="PendingScpDto.CallingWindow"/> means it stopped: amber while recent, grey after <see cref="RecentlyStopped"/>.
    /// </summary>
    public static ControllerCallStatus CallStatus(PendingScpDto item, DateTimeOffset nowUtc)
    {
        if (item.IsIpServer)
        {
            return IpServerStatus(item, nowUtc);
        }

        var lastCall = $"Last call {Ago(item.LastSeenAtUtc, nowUtc)}.";
        if (item.IsCallingAt(nowUtc))
        {
            return new("Calling now", "status-badge--success", $"{lastCall} It calls back every few seconds while it waits.");
        }

        return nowUtc - item.LastSeenAtUtc <= RecentlyStopped
            ? new("Stopped calling", "status-badge--warning status-badge--dot-off",
                $"{lastCall} It stopped calling back — unplugged, restarting, or its Host IP was changed.")
            : new("Not calling", "status-badge--neutral status-badge--dot-off",
                $"{lastCall} It appears again here when it next calls the Gateway.");
    }

    /// <summary>An IP Server controller is connected to once, to read its ID report; it does not call by itself.</summary>
    private static ControllerCallStatus IpServerStatus(PendingScpDto item, DateTimeOffset nowUtc) => item switch
    {
        { IsConnecting: true, LastConnectionError: { } error } => new("No answer yet", "status-badge--warning",
            $"Last attempt: {error}. The Gateway keeps trying. Check the address, the port and that the controller is set to IP Server."),
        { IsConnecting: true } => new("Connecting", "status-badge--warning",
            "The Gateway connects within about 10 seconds. If this does not change, check that the Gateway is running."),
        _ => new("Answered", "status-badge--success",
            $"Its ID report was read {Ago(item.LastSeenAtUtc, nowUtc)}; the Gateway disconnected again. Create a controller from it to keep it connected."),
    };

    /// <summary>"just now", "4 min ago", "3 h ago", "2 d ago".</summary>
    public static string Ago(DateTimeOffset value, DateTimeOffset nowUtc)
    {
        var elapsed = nowUtc - value;
        return elapsed switch
        {
            { TotalMinutes: < 1 } => "just now",
            { TotalHours: < 1 } => $"{(int)elapsed.TotalMinutes} min ago",
            { TotalDays: < 1 } => $"{(int)elapsed.TotalHours} h ago",
            _ => $"{(int)elapsed.TotalDays} d ago",
        };
    }

    /// <summary>"1 ON · 2 OFF · 3 OFF · 4 OFF". The SDK documents bits 0–2 (switches 1–3); bit 3 = switch 4 is assumed.</summary>
    public static string DipSwitches(int bits) =>
        string.Join(" · ", Enumerable.Range(0, SwitchCount).Select(bit => $"{bit + 1} {OnOff((bits >> bit) & 1)}"));

    private static string OnOff(int bit) => bit == 1 ? "ON" : "OFF";

    /// <summary>What the power-up setting means on an X1100 / X1100C.</summary>
    public static IReadOnlyList<string> DipMeaning(int bits)
    {
        var notes = new List<string>();
        notes.Add((bits & 0b0111) switch
        {
            0b000 => "Normal operating mode.",
            0b001 => "Default login (admin / password) enabled — set switch 1 OFF before commissioning.",
            0b010 => "Factory default communication settings — a downloaded configuration is not saved to flash.",
            0b011 => "Bulk erase prompt at power-up; default login enabled.",
            _ => "Switch 3 ON: unassigned setting (reserved).",
        });

        if ((bits & 0b1000) != 0)
        {
            notes.Add("Switch 4 ON: an X1100C reports and works as an X1100 (unassigned on the X1100).");
        }

        return notes;
    }

    public static string Tls(int status) =>
        (status & 0x02) != 0 ? "Enabled"
        : (status & 0x01) != 0 ? "Available, not enabled"
        : "Not available";

    public static string Cards(int stored, int capacity) =>
        string.Create(CultureInfo.InvariantCulture, $"{stored:N0} stored of {capacity:N0}");

    /// <summary>"In sync", "2 min 5 s ahead", "3 h behind". Includes the network delay of the report, so ±1 s is noise.</summary>
    public static string ClockOffset(double seconds)
    {
        var magnitude = TimeSpan.FromSeconds(Math.Round(Math.Abs(seconds)));
        if (magnitude < TimeSpan.FromSeconds(2))
        {
            return "In sync";
        }

        var text = magnitude switch
        {
            { TotalDays: >= 1 } => $"{(int)magnitude.TotalDays} d {magnitude.Hours} h",
            { TotalHours: >= 1 } => $"{magnitude.Hours} h {magnitude.Minutes} min",
            { TotalMinutes: >= 1 } => $"{magnitude.Minutes} min {magnitude.Seconds} s",
            _ => $"{magnitude.Seconds} s",
        };
        return $"{text} {(seconds > 0 ? "ahead" : "behind")}";
    }
}
