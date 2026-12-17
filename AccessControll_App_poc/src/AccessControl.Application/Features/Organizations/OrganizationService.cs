using AccessControl.Application.Features.Locations.Ports;
using AccessControl.Application.Features.Organizations.DTOs;
using AccessControl.Application.Features.Organizations.Interfaces;
using AccessControl.Application.Features.Organizations.Ports;
using AccessControl.Domain.Common.Results;
using OrganizationEntity = AccessControl.Domain.Entities.Organization;

namespace AccessControl.Application.Features.Organizations;

public sealed class OrganizationService(IOrganizationRepository repository, ILocationUsageLock usageLock) : IOrganizationService
{
    public async Task<Result<IReadOnlyList<OrganizationDto>>> ListAsync(CancellationToken cancellationToken) =>
        Result<IReadOnlyList<OrganizationDto>>.Success(await repository.ListAsync(cancellationToken));

    public async Task<Result<OrganizationDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var organization = await repository.GetByIdAsync(id, cancellationToken);

        return organization is null
            ? Result<OrganizationDto>.Failure(OrganizationErrors.NotFound, OrganizationErrors.NotFoundMessage)
            : Result<OrganizationDto>.Success(organization);
    }

    public async Task<Result<Guid>> CreateAsync(CreateOrganizationDto dto, CancellationToken cancellationToken)
    {
        var created = OrganizationEntity.Create(dto.Code, dto.Name, dto.Description);
        if (created.IsFailure)
        {
            return Result<Guid>.Failure(created.ErrorCode!, created.ErrorMessage!);
        }

        var organization = created.Value!;
        var unique = await CheckUniqueAsync(organization, excludeId: null, cancellationToken);
        if (unique.IsFailure)
        {
            return Result<Guid>.Failure(unique.ErrorCode!, unique.ErrorMessage!);
        }

        var saved = await repository.AddAsync(organization, cancellationToken);

        return saved.IsSuccess
            ? Result<Guid>.Success(organization.Id)
            : Result<Guid>.Failure(saved.ErrorCode!, saved.ErrorMessage!);
    }

    public async Task<Result> UpdateAsync(Guid id, UpdateOrganizationDto dto, CancellationToken cancellationToken)
    {
        var organization = await repository.GetForUpdateAsync(id, cancellationToken);
        if (organization is null)
        {
            return Result.Failure(OrganizationErrors.NotFound, OrganizationErrors.NotFoundMessage);
        }

        var updated = organization.Update(dto.Code, dto.Name, dto.Description);
        if (updated.IsFailure)
        {
            return updated;
        }

        var unique = await CheckUniqueAsync(organization, excludeId: id, cancellationToken);

        return unique.IsFailure
            ? unique
            : await repository.UpdateAsync(organization, dto.RowVersion, cancellationToken);
    }

    public Task<Result> DeleteAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken) =>
        usageLock.RunAsync(() => DeleteLockedAsync(id, rowVersion, cancellationToken), cancellationToken);

    private async Task<Result> DeleteLockedAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken)
    {
        var organization = await repository.GetForUpdateAsync(id, cancellationToken);
        if (organization is null)
        {
            return Result.Failure(OrganizationErrors.NotFound, OrganizationErrors.NotFoundMessage);
        }

        return await repository.HasSitesAsync(id, cancellationToken)
            ? Result.Failure(OrganizationErrors.HasSites, OrganizationErrors.HasSitesMessage)
            : await repository.DeleteAsync(organization, rowVersion, cancellationToken);
    }

    /// <summary>Friendly early checks; the filtered unique indexes are still the real guarantee.</summary>
    private async Task<Result> CheckUniqueAsync(OrganizationEntity organization, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (await repository.CodeExistsAsync(organization.Code, excludeId, cancellationToken))
        {
            return Result.Failure(OrganizationErrors.DuplicateCode, OrganizationErrors.DuplicateCodeMessage);
        }

        return await repository.NameExistsAsync(organization.Name, excludeId, cancellationToken)
            ? Result.Failure(OrganizationErrors.DuplicateName, OrganizationErrors.DuplicateNameMessage)
            : Result.Success();
    }
}
