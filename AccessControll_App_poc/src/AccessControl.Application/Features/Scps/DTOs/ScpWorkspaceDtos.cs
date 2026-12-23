using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.Scps.DTOs;

/// <summary>
/// Everything the hardware workspace shows for one controller: the draft configuration with each point's role,
/// readers and doors resolved to board terminals, checks, the changes since the last published version, and the live
/// state the Gateway last reported.
/// </summary>
public sealed record ScpWorkspaceDto(
    ScpDto Scp,
    IReadOnlyList<WorkspaceSioDto> Sios,
    IReadOnlyList<WorkspaceReaderDto> Readers,
    IReadOnlyList<WorkspaceDoorDto> Doors,
    IReadOnlyList<WorkspaceCheckDto> Checks,
    IReadOnlyList<ScpChangeDto> Changes,
    DateTimeOffset? StatusReportedAtUtc)
{
    public int WarningCount => Checks.Count(check => check.Severity == CheckSeverity.Warning);
}

public sealed record WorkspaceSioDto(
    SioPanelDto Panel,
    string Title,
    string Summary,
    string Source,
    int ReaderSlots,
    int GeneralInputs,
    IReadOnlyList<WorkspacePointDto> Inputs,
    IReadOnlyList<WorkspacePointDto> Outputs,
    IReadOnlyList<WorkspaceReaderDto> Readers,
    ElementStatusDto? Status,
    ElementStatusDto? CabinetTamperStatus,
    ElementStatusDto? PowerStatus,
    int BoardsOnPort1 = 0,
    int BoardsOnPort2 = 0)
{
    /// <summary>General inputs (doors, alarms) in use, out of <see cref="GeneralInputs"/>.</summary>
    public int InputsInUse => Inputs.Count(point => point.Dedicated == DedicatedInput.None && point.Role != PointRole.Unused);

    /// <summary>TAMPER / AC FAIL / BATT FAIL inputs: meant for monitoring the cabinet and power supply, not for doors.</summary>
    public int MonitoringInputs => Inputs.Count(point => point.Dedicated != DedicatedInput.None);

    public int MonitoringInUse => Inputs.Count(point => point.Dedicated != DedicatedInput.None && point.Role != PointRole.EnclosurePowerNotMonitored);


    public int RelaysInUse => Outputs.Count(point => point.Role == PointRole.DoorLock || point.IsNamed);
}

/// <summary>An input or relay with its board terminal label (as printed) and derived role.</summary>
public sealed record WorkspacePointDto(
    Guid Id,
    short SioNumber,
    short Number,
    string Terminal,
    string Name,
    PointRole Role,
    WorkspaceDoorRefDto? Door,
    InputContact? Contact,
    bool Supervised,
    bool Monitored,
    DedicatedInput Dedicated,
    short? PulseSeconds,
    ElementStatusDto? Status)
{
    /// <summary>Points are created named after their terminal; a different name means a user labelled what is wired.</summary>
    public bool IsNamed => !string.Equals(Name, Terminal, StringComparison.OrdinalIgnoreCase);
}

public sealed record WorkspaceDoorRefDto(Guid Id, short Number, string Name, string Use, int ColorIndex, string? Code = null);

public sealed record WorkspaceReaderDto(
    ReaderDto Reader,
    string Terminal,
    WorkspaceDoorRefDto? Door,
    ElementStatusDto? Status);

public sealed record WorkspaceDoorDto(
    DoorDto Door,
    string EntryReaderAt,
    string? ExitReaderAt,
    string LockAt,
    string? ContactAt,
    string? ExitButtonAt,
    bool EntryReaderHasKeypad,
    IReadOnlyList<short> SioNumbers,
    int ColorIndex,
    IReadOnlyList<WorkspaceCheckDto> Checks,
    ElementStatusDto? Status);

public enum CheckSeverity
{
    Note = 1,
    Warning = 2,
}

/// <summary>A non-blocking finding about the draft (blocking rules are enforced by the domain on save).</summary>
public sealed record WorkspaceCheckDto(CheckSeverity Severity, string Area, string Text);

public enum ChangeKind
{
    Added = 1,
    Changed = 2,
    Removed = 3,
}

/// <summary>One difference between the draft and the last published version.</summary>
public sealed record ScpChangeDto(ChangeKind Kind, string Area, string Text);

/// <summary>How a status reads at a glance; the text says what exactly was reported.</summary>
public enum StatusTone
{
    Ok = 1,
    Active = 2,
    Warning = 3,
    Fault = 4,
    Offline = 5,
    Unknown = 6,
}

public sealed record ElementStatusDto(StatusTone Tone, string Text, DateTimeOffset ReportedAtUtc);

/// <summary>A raw state row the Gateway stored from a status reply (codes as the SDK reports them).</summary>
public sealed record HardwareStateDto(
    HardwareElementKind Kind,
    short Sio,
    short Number,
    short Status,
    short Detail1,
    short Detail2,
    short Detail3,
    DateTimeOffset ReportedAtUtc);
