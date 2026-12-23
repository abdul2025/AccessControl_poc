using AccessControl.Application.Features.ControllerCommands.DTOs;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Enums.Scps;
using Microsoft.AspNetCore.Mvc;

namespace AccessControl.Web.Features.Scps.Models;

/// <summary>The workspace's views, in rail order.</summary>
public static class WorkspaceViews
{
    public const string Map = "map";
    public const string Boards = "boards";
    public const string Readers = "readers";
    public const string Doors = "doors";
    public const string Power = "power";
    public const string Points = "points";
    public const string Review = "review";
    public const string Status = "status";

    public static readonly IReadOnlyList<(string Id, string Label, string Icon)> All =
    [
        (Map, "System map", "map"),
        (Boards, "I/O boards", "board"),
        (Readers, "Readers", "reader"),
        (Doors, "Access points", "door"),
        (Power, "Enclosure & power", "power"),
        (Points, "Inputs & relays", "points"),
        (Review, "Review & publish", "check"),
        (Status, "Live status", "pulse"),
    ];

    public static string Normalize(string? view) =>
        All.Any(item => item.Id == view) ? view! : Map;
}

/// <param name="RecentCommands">Latest outbox commands (reader linking), loaded for the Readers view only.</param>
public sealed record ScpWorkspaceViewModel(ScpWorkspaceDto Workspace, string View, IReadOnlyList<ControllerCommandDto>? RecentCommands = null)
{
    public IReadOnlyList<ControllerCommandDto> Commands => RecentCommands ?? [];

    public ScpDto Scp => Workspace.Scp;

    public Guid Id => Scp.Id;

    public string RowVersion => Convert.ToBase64String(Scp.RowVersion);

    public string DisplayName => $"SCP {Scp.ScpNumber} — {Scp.Name}";

    public string PartialName => "_Ws" + char.ToUpperInvariant(View[0]) + View[1..];

    public bool IsOnline => Scp.Connection?.IsOnline == true;

    public bool CanPublish => Scp.LatestVersion is null || Scp.HasUnpublishedChanges;

    public string PublishLabel => Scp.LatestVersion is not { } latest
        ? "Publish version 1"
        : Scp.HasUnpublishedChanges ? $"Publish version {latest.Version + 1}" : "Publish again";

    /// <summary>The badge next to each rail entry.</summary>
    public string? CountFor(string view) => view switch
    {
        WorkspaceViews.Boards => Workspace.Sios.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
        WorkspaceViews.Readers => Workspace.Readers.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
        WorkspaceViews.Doors => Workspace.Doors.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
        WorkspaceViews.Power => $"{Workspace.Sios.Count(sio => sio.Inputs.Any(point => point.Role == PointRole.EnclosurePower))}/{Workspace.Sios.Count}",
        WorkspaceViews.Review => Workspace.WarningCount > 0 ? $"{Workspace.WarningCount} to check" : Scp.HasUnpublishedChanges || Scp.LatestVersion is null ? "draft" : "ready",
        WorkspaceViews.Status => IsOnline ? "online" : "offline",
        _ => null,
    };

    public bool CountIsWarning(string view) =>
        (view == WorkspaceViews.Review && Workspace.WarningCount > 0) || (view == WorkspaceViews.Status && !IsOnline);

    public string ViewUrl(IUrlHelper url, string view) =>
        url.Action("Workspace", "Scps", new { id = Id, view })!;
}

/// <summary>Display text, descriptions and CSS hooks for the workspace (views never ToString() an enum).</summary>
public static class WorkspaceLabels
{
    public static string ToLabel(PointRole role) => role switch
    {
        PointRole.DoorContact => "Door contact",
        PointRole.ExitButton => "Exit button",
        PointRole.DoorLock => "Lock",
        PointRole.AlarmInput => "Alarm input",
        PointRole.EnclosurePower => "Enclosure / power",
        PointRole.EnclosurePowerNotMonitored => "Enclosure / power (not monitored)",
        PointRole.AuxiliaryRelay => "Auxiliary relay",
        _ => "Not used",
    };

    /// <summary>Compact role text for the board drawing's terminal captions.</summary>
    public static string ToShortLabel(PointRole role) => role switch
    {
        PointRole.DoorContact => "Contact",
        PointRole.ExitButton => "Exit button",
        PointRole.DoorLock => "Lock",
        PointRole.AlarmInput => "Alarm input",
        PointRole.EnclosurePower => "Monitored",
        PointRole.EnclosurePowerNotMonitored => "Not monitored",
        PointRole.AuxiliaryRelay => "Auxiliary",
        _ => "Not used",
    };

    /// <summary>What the role means on the controller — matches what the command compiler sends.</summary>
    public static string ToDescription(PointRole role) => role switch
    {
        PointRole.DoorContact => "Part of an access point (command 115): tells the controller the door or gate is open, so it can report forced-open and held-open.",
        PointRole.ExitButton => "Part of an access point (command 115): request-to-exit; releases it from the inside without a badge.",
        PointRole.DoorLock => "Part of an access point (command 115): released when access is granted, for the unlock time.",
        PointRole.AlarmInput => "Monitored input (command 113): every change of state is reported as an event.",
        PointRole.EnclosurePower => "Monitored enclosure / power-supply input (command 113): reports tamper or power faults.",
        PointRole.EnclosurePowerNotMonitored => "Not monitored: no events until the wiring is confirmed and monitoring is turned on.",
        PointRole.AuxiliaryRelay => "Free relay set up as a control point (command 114) so the host can switch it later (sirens, lights, barriers).",
        _ => "Not wired to anything yet. Turn on Monitored to report it as an alarm input.",
    };

    public static string ToCss(PointRole role) => role switch
    {
        PointRole.DoorContact or PointRole.ExitButton or PointRole.DoorLock => "door",
        PointRole.AlarmInput => "alarm",
        PointRole.EnclosurePower => "power",
        PointRole.AuxiliaryRelay => "aux",
        _ => "unused",
    };

    public static string ToCss(StatusTone tone) => tone switch
    {
        StatusTone.Ok => "ok",
        StatusTone.Active => "active",
        StatusTone.Warning => "warning",
        StatusTone.Fault => "fault",
        StatusTone.Offline => "offline",
        _ => "unknown",
    };

    public static string ToLabel(ChangeKind kind) => kind switch
    {
        ChangeKind.Added => "Added",
        ChangeKind.Removed => "Removed",
        _ => "Changed",
    };

    public static string ToCss(ChangeKind kind) => kind switch
    {
        ChangeKind.Added => "success",
        ChangeKind.Removed => "danger",
        _ => "info",
    };

    public static string AreaLabel(string area) => area switch
    {
        "boards" => "I/O boards",
        "inputs" => "Inputs",
        "relays" => "Relays",
        "readers" => "Readers",
        "doors" => "Access points",
        "card formats" => "Card formats (all controllers)",
        "power" => "Enclosure & power",
        "controller" => "Controller",
        _ => area,
    };

    public static string AreaView(string area) => area switch
    {
        "boards" => WorkspaceViews.Boards,
        "inputs" or "relays" => WorkspaceViews.Points,
        "readers" => WorkspaceViews.Readers,
        "doors" => WorkspaceViews.Doors,
        "power" => WorkspaceViews.Power,
        _ => WorkspaceViews.Map,
    };

    public static string ShortModel(SioModel model) => model switch
    {
        SioModel.X1100Internal => "X1100",
        SioModel.X100 => "X100",
        SioModel.X100B => "X100B",
        SioModel.X200 => "X200",
        SioModel.X300 => "X300",
        _ => "SIO",
    };

    /// <summary>Binary DIP positions for an RS-485 address: switch 1 = 1, 2 = 2, 3 = 4, 4 = 8, 5 = 16.</summary>
    public static bool DipOn(int address, int switchNumber) => ((address >> (switchNumber - 1)) & 1) == 1;

    /// <summary>
    /// Speed of the RS-485 IO module ports: command 108 sends baud −1 = 115,200 bps (SDK §6.2; spec §6.4). On the
    /// boards' DIP switches 6-7 that is OFF / OFF (install guides: 9,600 = ON/OFF, 19,200 = OFF/ON, 38,400 = ON/ON).
    /// </summary>
    public const string Rs485BaudText = "115,200 bps";

    /// <summary>Switches 6-7 for <see cref="Rs485BaudText"/> as bits (switch 6 = 1, switch 7 = 2): both OFF.</summary>
    public const int Rs485BaudDip = 0;
}

/// <summary>What the door plan drawing shows; <c>null</c> = not chosen (drawn dashed).</summary>
public sealed record DoorPlanModel(string? EntryReader, string? ExitReader, string? Lock, string? Contact, string? ExitButton, int ColorIndex, AccessPointType Type)
{
    public static DoorPlanModel From(WorkspaceDoorDto door) =>
        new(door.EntryReaderAt, door.ExitReaderAt, door.LockAt, door.ContactAt, door.ExitButtonAt, door.ColorIndex, door.Door.Type);
}
