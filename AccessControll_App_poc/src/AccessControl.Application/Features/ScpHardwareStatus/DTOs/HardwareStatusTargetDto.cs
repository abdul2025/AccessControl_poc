namespace AccessControl.Application.Features.ScpHardwareStatus.DTOs;

/// <summary>An accepted, online controller the Gateway asks for status: how many SIOs / ACRs to request.</summary>
/// <param name="SioCount">Highest configured SIO number + 1 (404 first = 0, count).</param>
/// <param name="AcrCount">Highest configured ACR number + 1, entry and paired exit ACRs (407 first = 0, count); 0 = no doors.</param>
public sealed record HardwareStatusTargetDto(Guid ScpId, int DriverScpId, int SioCount, int AcrCount);
