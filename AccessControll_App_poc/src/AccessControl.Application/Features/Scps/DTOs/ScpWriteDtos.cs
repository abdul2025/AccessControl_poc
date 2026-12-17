using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.Scps.DTOs;

/// <param name="UtcOffsetHours">Controller local time zone, e.g. 3 for UTC+03:00 (converted to the SDK GMT offset).</param>
/// <param name="PinDigits">The longest PIN the controller can store; fixed at creation (1105).</param>
/// <param name="PendingScpId">
/// The available controller this record is for. Every controller is created from one: serial, connection mode, address
/// and model come from it, so they are not here.
/// </param>
public sealed record CreateScpDto(
    Guid PendingScpId,
    Guid SiteId,
    Guid? InstalledInId,
    string Name,
    short ScpNumber,
    string? Description,
    double UtcOffsetHours,
    short PinDigits);

/// <summary>What an available controller's ID report (and, for IP Server, its address) puts on the new record.</summary>
public sealed record PendingScpIdentityDto(int SerialNumber, ConnectionMode ConnectionMode, string? IpAddress, int? Port);

/// <summary>Model and allocation are not here: they are fixed at creation (spec §3.7 rule 4a).</summary>
public sealed record UpdateScpDto(
    Guid SiteId,
    Guid? InstalledInId,
    string Name,
    short ScpNumber,
    ConnectionMode ConnectionMode,
    int? SerialNumber,
    string? IpAddress,
    int? Port,
    string? Description,
    byte[] RowVersion);
