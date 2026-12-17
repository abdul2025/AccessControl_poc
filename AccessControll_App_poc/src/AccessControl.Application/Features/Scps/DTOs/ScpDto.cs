using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.Scps.DTOs;

public sealed record ScpDto(
    Guid Id,
    Guid SiteId,
    string SitePath,
    string SiteName,
    Guid? InstalledInId,
    string? InstalledIn,
    string Name,
    short ScpNumber,
    ScpModel Model,
    ConnectionMode ConnectionMode,
    int? SerialNumber,
    string? IpAddress,
    int? Port,
    string? Description,
    ScpAllocationDto Allocation,
    ScpSyncStatus SyncStatus,
    int? PublishedVersion,
    int? AppliedVersion,
    bool CanChangeScpNumber,
    bool IsIdentityLocked,
    bool HasUnpublishedChanges,
    ScpVersionSummaryDto? LatestVersion,
    ScpConnectionDto? Connection,
    ScpApplyRunDto? LatestApplyRun,
    IReadOnlyList<SioPanelDto> SioPanels,
    short? NextFreeSioNumber,
    IReadOnlyList<ReaderDto> Readers,
    IReadOnlyList<DoorDto> Doors,
    short? NextFreeDoorNumber,
    DateTimeOffset CreatedAtUtc,
    string? CreatedBy,
    DateTimeOffset? UpdatedAtUtc,
    string? UpdatedBy,
    byte[] RowVersion);

/// <summary>Allocation values sent with 1107 / 1105; fixed at creation.</summary>
public sealed record ScpAllocationDto(int Transactions, int Cards, short AccessLevelsPerCard, int GmtOffsetSeconds, short PinDigits)
{
    public double UtcOffsetHours => -GmtOffsetSeconds / 3600d;
}

/// <summary>An SIO on the controller with its points and its reader capacity from the model catalog.</summary>
public sealed record SioPanelDto(
    Guid Id,
    short Number,
    SioModel Model,
    SioPort Port,
    short Address,
    string Name,
    Guid? InstalledInId,
    string? InstalledIn,
    int ReaderPorts,
    IReadOnlyList<InputPointDto> Inputs,
    IReadOnlyList<OutputPointDto> Outputs)
{
    public bool IsInternal => Port == SioPort.Internal;
}

public sealed record InputPointDto(
    Guid Id,
    short Number,
    string Name,
    InputContact Contact,
    bool Supervised,
    bool Monitored,
    DedicatedInput Dedicated);

public sealed record OutputPointDto(Guid Id, short Number, string Name, short PulseSeconds);
