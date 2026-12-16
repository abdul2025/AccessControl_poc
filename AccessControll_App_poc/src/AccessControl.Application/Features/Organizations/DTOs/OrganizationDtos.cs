namespace AccessControl.Application.Features.Organizations.DTOs;

public sealed record OrganizationDto(Guid Id, string Code, string Name, string? Description, int SiteCount, byte[] RowVersion);

public sealed record CreateOrganizationDto(string Code, string Name, string? Description);

public sealed record UpdateOrganizationDto(string Code, string Name, string? Description, byte[] RowVersion);
