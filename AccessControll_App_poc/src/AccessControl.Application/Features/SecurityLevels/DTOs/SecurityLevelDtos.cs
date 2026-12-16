namespace AccessControl.Application.Features.SecurityLevels.DTOs;

/// <param name="LocationCount">Locations set to this level directly; rooms that follow their area are not counted.</param>
public sealed record SecurityLevelDto(
    Guid Id,
    string Code,
    string Name,
    int Rank,
    int? ReviewMonths,
    bool OwnerMustApprove,
    string? Description,
    int LocationCount,
    byte[] RowVersion);

public sealed record CreateSecurityLevelDto(string Code, string Name, int? ReviewMonths, bool OwnerMustApprove, string? Description);

public sealed record UpdateSecurityLevelDto(
    string Code,
    string Name,
    int? ReviewMonths,
    bool OwnerMustApprove,
    string? Description,
    byte[] RowVersion);
