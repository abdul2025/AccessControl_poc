using AccessControl.Application.Common.Paging;
using AccessControl.Application.Features.Locations.DTOs;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.Locations.Interfaces;

public interface ILocationService
{
    Task<Result<PagedResponse<LocationListItemDto>>> ListAsync(LocationListFilter filter, PagedRequest request, CancellationToken cancellationToken);

    Task<Result<LocationDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<Guid>> CreateSiteAsync(CreateSiteDto dto, CancellationToken cancellationToken);

    /// <summary>Adds a building, area or room inside another location.</summary>
    Task<Result<Guid>> CreateInsideAsync(CreateLocationInsideDto dto, CancellationToken cancellationToken);

    Task<Result> UpdateAsync(Guid id, UpdateLocationDto dto, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken);
}
