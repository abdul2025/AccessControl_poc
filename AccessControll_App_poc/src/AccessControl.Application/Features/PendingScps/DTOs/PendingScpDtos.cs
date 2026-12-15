using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.PendingScps.DTOs;

/// <summary>Which controllers the Available controllers page lists.</summary>
public enum PendingScpView
{
    /// <summary>Called in or connected to, not linked to a controller record, not rejected.</summary>
    Available = 1,

    /// <summary>Linked: a controller record now carries the serial.</summary>
    Linked = 2,

    Rejected = 3,
}

/// <summary>
/// A controller that called in (IP Client) or was connected to (IP Server), with what its ID report said, and the record
/// it is linked to, if any.
/// </summary>
/// <param name="SerialNumber"><c>null</c> until an IP Server controller has answered.</param>
/// <param name="IsConnecting">IP Server: the Gateway is connecting to read the ID report.</param>
public sealed record PendingScpDto(
    Guid Id,
    int? SerialNumber,
    ConnectionMode ConnectionMode,
    string? IpAddress,
    int? Port,
    bool IsConnecting,
    string? LastConnectionError,
    int DeviceId,
    string DeviceName,
    string FirmwareVersion,
    string MacAddress,
    int ReportedScpId,
    int DriverScpId,
    int DeviceVersion,
    int DipSwitchesAtPowerUp,
    int DipSwitchesCurrent,
    int TlsStatus,
    int CardCapacity,
    int CardsStored,
    double ClockOffsetSeconds,
    DateTimeOffset FirstSeenAtUtc,
    DateTimeOffset LastSeenAtUtc,
    PendingScpStatus Status,
    LinkedScpDto? LinkedScp)
{
    /// <summary>Seen within this window = still calling in (it retries every few seconds while not accepted).</summary>
    public static readonly TimeSpan CallingWindow = TimeSpan.FromSeconds(60);

    public bool IsCallingAt(DateTimeOffset nowUtc) => nowUtc - LastSeenAtUtc <= CallingWindow;

    /// <summary>A controller can be created from it: identified, not rejected and on no controller record.</summary>
    public bool IsAvailable => Status == PendingScpStatus.Pending && LinkedScp is null && SerialNumber is not null && !IsConnecting;

    public bool IsIpServer => ConnectionMode == ConnectionMode.IpServer;

    /// <summary>"192.168.0.251:3001"; <c>null</c> for IP Client (no reply carries its address).</summary>
    public string? Address => IpAddress is null ? null : $"{IpAddress}:{Port}";

    /// <summary>
    /// False for rows stored before the report details were kept (the migration fills 0). A real ID report never has
    /// hardware version 0, and a linked controller's row is no longer refreshed.
    /// </summary>
    public bool HasReportDetails => DeviceVersion != 0;
}

public sealed record PendingScpCountsDto(int Available, int Linked, int Rejected)
{
    public int For(PendingScpView view) => view switch
    {
        PendingScpView.Linked => Linked,
        PendingScpView.Rejected => Rejected,
        _ => Available,
    };
}

public sealed record LinkedScpDto(Guid Id, short ScpNumber, string Name);

/// <summary>An IP Client controller record without a serial — one that a called-in controller can be linked to.</summary>
public sealed record LinkCandidateDto(Guid Id, short ScpNumber, string Name, string SiteName);
