using AccessControl.Application.Common.Paging;
using AccessControl.Application.Features.Locations.DTOs;
using AccessControl.Application.Features.Locations.Interfaces;
using AccessControl.Application.Features.Locations.Ports;
using AccessControl.Application.Features.Scps;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Enums.Locations;
using LocationEntity = AccessControl.Domain.Entities.Location;

namespace AccessControl.Application.Features.Locations;

public sealed class LocationService(ILocationRepository repository, ILocationUsageLock usageLock) : ILocationService
{
    public async Task<Result<PagedResponse<LocationListItemDto>>> ListAsync(
        LocationListFilter filter,
        PagedRequest request,
        CancellationToken cancellationToken) =>
        Result<PagedResponse<LocationListItemDto>>.Success(await repository.ListAsync(filter, request, cancellationToken));

    public async Task<Result<LocationDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var location = await repository.GetByIdAsync(id, cancellationToken);

        return location is null
            ? Result<LocationDto>.Failure(LocationErrors.NotFound, LocationErrors.NotFoundMessage)
            : Result<LocationDto>.Success(location);
    }

    public Task<Result<Guid>> CreateSiteAsync(CreateSiteDto dto, CancellationToken cancellationToken) =>
        usageLock.RunAsync(
            () => AddAsync(
                LocationEntity.CreateSite(dto.OrganizationId, dto.CityId, dto.Code, dto.Name, dto.Description),
                cancellationToken),
            cancellationToken);

    public Task<Result<Guid>> CreateInsideAsync(CreateLocationInsideDto dto, CancellationToken cancellationToken) =>
        usageLock.RunAsync(() => CreateInsideLockedAsync(dto, cancellationToken), cancellationToken);

    public Task<Result> UpdateAsync(Guid id, UpdateLocationDto dto, CancellationToken cancellationToken) =>
        usageLock.RunAsync(() => UpdateLockedAsync(id, dto, cancellationToken), cancellationToken);

    public Task<Result> DeleteAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken) =>
        usageLock.RunAsync(() => DeleteLockedAsync(id, rowVersion, cancellationToken), cancellationToken);

    private async Task<Result<Guid>> CreateInsideLockedAsync(CreateLocationInsideDto dto, CancellationToken cancellationToken)
    {
        if (await repository.GetAsync(dto.ParentId, cancellationToken) is not { } parent)
        {
            return Result<Guid>.Failure(LocationErrors.ParentNotFound, LocationErrors.ParentNotFoundMessage);
        }

        var parentIsSubArea = parent.Level == LocationLevel.Area
            && await GetParentLevelAsync(parent, cancellationToken) == LocationLevel.Area;

        var created = LocationEntity.CreateInside(
            parent,
            parentIsSubArea,
            dto.Level,
            dto.Code,
            dto.Name,
            dto.SecurityLevelId,
            dto.Description);

        return await AddAsync(created, cancellationToken);
    }

    private async Task<Result> UpdateLockedAsync(Guid id, UpdateLocationDto dto, CancellationToken cancellationToken)
    {
        var location = await repository.GetForUpdateAsync(id, cancellationToken);
        if (location is null)
        {
            return Result.Failure(LocationErrors.NotFound, LocationErrors.NotFoundMessage);
        }

        Result updated;
        if (location.Level == LocationLevel.Site)
        {
            updated = location.UpdateSite(
                dto.OrganizationId ?? Guid.Empty,
                dto.CityId ?? Guid.Empty,
                dto.Code,
                dto.Name,
                dto.Description);
        }
        else if (await GetParentLevelAsync(location, cancellationToken) is { } parentLevel)
        {
            updated = location.UpdateInside(parentLevel, dto.Code, dto.Name, dto.SecurityLevelId, dto.Description);
        }
        else
        {
            return Result.Failure(LocationErrors.ParentNotFound, LocationErrors.ParentNotFoundMessage);
        }

        if (updated.IsFailure)
        {
            return updated;
        }

        var checkedRules = await CheckDatabaseRulesAsync(location, excludeId: id, cancellationToken);

        return checkedRules.IsFailure
            ? checkedRules
            : await repository.UpdateAsync(location, dto.RowVersion, cancellationToken);
    }

    private async Task<Result> DeleteLockedAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken)
    {
        var location = await repository.GetForUpdateAsync(id, cancellationToken);
        if (location is null)
        {
            return Result.Failure(LocationErrors.NotFound, LocationErrors.NotFoundMessage);
        }

        // A location in use cannot be deleted (spec §3.8 rule 1).
        if (await repository.HasLocationsInsideAsync(id, cancellationToken))
        {
            return Result.Failure(LocationErrors.HasLocations, LocationErrors.HasLocationsMessage);
        }

        if (await repository.HasAccessPointsAsync(id, cancellationToken))
        {
            return Result.Failure(LocationErrors.HasAccessPoints, LocationErrors.HasAccessPointsMessage);
        }

        return await repository.HasScpsAsync(id, cancellationToken)
            ? Result.Failure(LocationErrors.HasScps, LocationErrors.HasScpsMessage)
            : await repository.DeleteAsync(location, rowVersion, cancellationToken);
    }

    private async Task<LocationLevel?> GetParentLevelAsync(LocationEntity location, CancellationToken cancellationToken) =>
        location.ParentId is { } parentId
            ? (await repository.GetAsync(parentId, cancellationToken))?.Level
            : null;

    private async Task<Result<Guid>> AddAsync(Result<LocationEntity> created, CancellationToken cancellationToken)
    {
        if (created.IsFailure)
        {
            return Result<Guid>.Failure(created.ErrorCode!, created.ErrorMessage!);
        }

        var location = created.Value!;
        var checkedRules = await CheckDatabaseRulesAsync(location, excludeId: null, cancellationToken);
        if (checkedRules.IsFailure)
        {
            return Result<Guid>.Failure(checkedRules.ErrorCode!, checkedRules.ErrorMessage!);
        }

        var saved = await repository.AddAsync(location, cancellationToken);

        return saved.IsSuccess
            ? Result<Guid>.Success(location.Id)
            : Result<Guid>.Failure(saved.ErrorCode!, saved.ErrorMessage!);
    }

    /// <summary>Friendly early checks; foreign keys and the filtered unique indexes are still the real guarantee.</summary>
    private async Task<Result> CheckDatabaseRulesAsync(LocationEntity location, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (location.OrganizationId is { } organizationId
            && !await repository.OrganizationExistsAsync(organizationId, cancellationToken))
        {
            return Result.Failure(LocationErrors.OrganizationNotFound, LocationErrors.OrganizationNotFoundMessage);
        }

        if (location.CityId is { } cityId && !await repository.CityExistsAsync(cityId, cancellationToken))
        {
            return Result.Failure(LocationErrors.City, LocationErrors.CityNotFoundMessage);
        }

        if (location.SecurityLevelId is { } securityLevelId
            && !await repository.SecurityLevelExistsAsync(securityLevelId, cancellationToken))
        {
            return Result.Failure(LocationErrors.SecurityLevel, LocationErrors.SecurityLevelNotFoundMessage);
        }

        if (await repository.CodeExistsBesideAsync(location, excludeId, cancellationToken))
        {
            return Result.Failure(LocationErrors.DuplicateCode, LocationErrors.DuplicateCodeMessage);
        }

        // Area "2" in B1 would give its first door the name of the second door into B1.
        if (location.ParentId is { } parentId
            && AccessPointCodes.OrderLike(location.Code) is { } number
            && await repository.AccessPointNumberExistsAsync(parentId, number, cancellationToken))
        {
            return Result.Failure(LocationErrors.CodeIsAccessPointNumber, LocationErrors.CodeIsAccessPointNumberMessage);
        }

        return await repository.NameExistsBesideAsync(location, excludeId, cancellationToken)
            ? Result.Failure(LocationErrors.DuplicateName, LocationErrors.DuplicateNameMessage)
            : Result.Success();
    }
}
