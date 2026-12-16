using AccessControl.Application.Features.Organizations.DTOs;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.Organizations.Interfaces;

public interface IOrganizationService
{
    Task<Result<IReadOnlyList<OrganizationDto>>> ListAsync(CancellationToken cancellationToken);

    Task<Result<OrganizationDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<Guid>> CreateAsync(CreateOrganizationDto dto, CancellationToken cancellationToken);

    Task<Result> UpdateAsync(Guid id, UpdateOrganizationDto dto, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken);
}
