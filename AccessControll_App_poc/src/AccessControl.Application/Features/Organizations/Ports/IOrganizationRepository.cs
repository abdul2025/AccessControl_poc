using AccessControl.Application.Features.Organizations.DTOs;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;

namespace AccessControl.Application.Features.Organizations.Ports;

public interface IOrganizationRepository
{
    Task<IReadOnlyList<OrganizationDto>> ListAsync(CancellationToken cancellationToken);

    Task<OrganizationDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Loads a tracked entity for a write in the same operation.</summary>
    Task<Organization?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken cancellationToken);

    Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken cancellationToken);

    Task<bool> HasSitesAsync(Guid id, CancellationToken cancellationToken);

    Task<Result> AddAsync(Organization organization, CancellationToken cancellationToken);

    /// <summary>Fails with a concurrency error when the record changed since it was read.</summary>
    Task<Result> UpdateAsync(Organization organization, byte[] expectedRowVersion, CancellationToken cancellationToken);

    /// <summary>Soft-deletes; fails with a concurrency error when the record changed since it was read.</summary>
    Task<Result> DeleteAsync(Organization organization, byte[] expectedRowVersion, CancellationToken cancellationToken);
}
