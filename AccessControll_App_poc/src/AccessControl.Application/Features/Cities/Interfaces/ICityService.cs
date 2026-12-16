using AccessControl.Application.Features.Cities.DTOs;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.Cities.Interfaces;

public interface ICityService
{
    Task<Result<IReadOnlyList<CityDto>>> ListAsync(CancellationToken cancellationToken);

    Task<Result<CityDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<Guid>> CreateAsync(CreateCityDto dto, CancellationToken cancellationToken);

    Task<Result> UpdateAsync(Guid id, UpdateCityDto dto, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken);
}
