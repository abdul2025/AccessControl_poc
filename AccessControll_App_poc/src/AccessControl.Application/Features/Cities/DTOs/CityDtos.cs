namespace AccessControl.Application.Features.Cities.DTOs;

public sealed record CityDto(Guid Id, string Code, string Name, int SiteCount, byte[] RowVersion);

public sealed record CreateCityDto(string Code, string Name);

public sealed record UpdateCityDto(string Code, string Name, byte[] RowVersion);
