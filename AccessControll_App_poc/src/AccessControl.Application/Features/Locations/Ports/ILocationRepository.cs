using AccessControl.Application.Common.Paging;
using AccessControl.Application.Features.Locations.DTOs;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;

namespace AccessControl.Application.Features.Locations.Ports;

public interface ILocationRepository
{
    Task<PagedResponse<LocationListItemDto>> ListAsync(LocationListFilter filter, PagedRequest request, CancellationToken cancellationToken);

    Task<LocationDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Loads an entity to check a rule against; not tracked.</summary>
    Task<Location?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Loads a tracked entity for a write in the same operation.</summary>
    Task<Location?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> OrganizationExistsAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<bool> CityExistsAsync(Guid cityId, CancellationToken cancellationToken);

    Task<bool> SecurityLevelExistsAsync(Guid securityLevelId, CancellationToken cancellationToken);

    /// <summary>Looks beside the location: in the same parent, or among the organization's sites.</summary>
    Task<bool> CodeExistsBesideAsync(Location location, Guid? excludeId, CancellationToken cancellationToken);

    /// <inheritdoc cref="CodeExistsBesideAsync"/>
    Task<bool> NameExistsBesideAsync(Location location, Guid? excludeId, CancellationToken cancellationToken);

    /// <summary>True when an access point into this location carries the number in its generated name.</summary>
    Task<bool> AccessPointNumberExistsAsync(Guid leadsToId, short number, CancellationToken cancellationToken);

    Task<bool> HasLocationsInsideAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>True when an access point leads to or comes from this location.</summary>
    Task<bool> HasAccessPointsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>True when a controller belongs to this site, or a controller or board is installed in this location.</summary>
    Task<bool> HasScpsAsync(Guid id, CancellationToken cancellationToken);

    Task<Result> AddAsync(Location location, CancellationToken cancellationToken);

    /// <summary>Fails with a concurrency error when the record changed since it was read.</summary>
    Task<Result> UpdateAsync(Location location, byte[] expectedRowVersion, CancellationToken cancellationToken);

    /// <summary>Soft-deletes; fails with a concurrency error when the record changed since it was read.</summary>
    Task<Result> DeleteAsync(Location location, byte[] expectedRowVersion, CancellationToken cancellationToken);
}
