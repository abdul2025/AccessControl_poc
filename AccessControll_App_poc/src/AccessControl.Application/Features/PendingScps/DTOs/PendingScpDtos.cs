using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.PendingScps.DTOs;

/// <summary>Which controllers the Available controllers page lists.</summary>
public enum PendingScpView
{
    /// <summary>Called in, not linked to a controller record, not rejected.</summary>
    Available = 1,

    /// <summary>Linked: a controller record now carries the serial.</summary>
    Linked = 2,

    Rejected = 3,
}

/// <summary>A controller that called in (IP Client) with what its ID report said, and the record it is linked to, if any.</summary>
public sealed record PendingScpDto(
    Guid Id,
    int SerialNumber,
    int DeviceId,
    string DeviceName,
    string FirmwareVersion,
    string MacAddress,
    int ReportedScpId,
    int DriverScpId,
    DateTimeOffset FirstSeenAtUtc,
    DateTimeOffset LastSeenAtUtc,
    PendingScpStatus Status,
    LinkedScpDto? LinkedScp)
{
    /// <summary>Seen within this window = still calling in (it retries every few seconds while not accepted).</summary>
    public static readonly TimeSpan CallingWindow = TimeSpan.FromSeconds(60);

    public bool IsCallingAt(DateTimeOffset nowUtc) => nowUtc - LastSeenAtUtc <= CallingWindow;
}

public sealed record LinkedScpDto(Guid Id, short ScpNumber, string Name);

/// <summary>An IP Client controller record without a serial — one that a called-in controller can be linked to.</summary>
public sealed record LinkCandidateDto(Guid Id, short ScpNumber, string Name, string SiteName);
