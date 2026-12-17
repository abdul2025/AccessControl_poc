using AccessControl.Application.Features.Cities.DTOs;
using AccessControl.Application.Features.Cities.Interfaces;
using AccessControl.Application.Features.Cities.Ports;
using AccessControl.Application.Features.Locations.Ports;
using AccessControl.Domain.Common.Results;
using CityEntity = AccessControl.Domain.Entities.City;

namespace AccessControl.Application.Features.Cities;

public sealed class CityService(ICityRepository repository, ILocationUsageLock usageLock) : ICityService
{
    public async Task<Result<IReadOnlyList<CityDto>>> ListAsync(CancellationToken cancellationToken) =>
        Result<IReadOnlyList<CityDto>>.Success(await repository.ListAsync(cancellationToken));

    public async Task<Result<CityDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var city = await repository.GetByIdAsync(id, cancellationToken);

        return city is null
            ? Result<CityDto>.Failure(CityErrors.NotFound, CityErrors.NotFoundMessage)
            : Result<CityDto>.Success(city);
    }

    public async Task<Result<Guid>> CreateAsync(CreateCityDto dto, CancellationToken cancellationToken)
    {
        var created = CityEntity.Create(dto.Code, dto.Name);
        if (created.IsFailure)
        {
            return Result<Guid>.Failure(created.ErrorCode!, created.ErrorMessage!);
        }

        var city = created.Value!;
        var unique = await CheckUniqueAsync(city, excludeId: null, cancellationToken);
        if (unique.IsFailure)
        {
            return Result<Guid>.Failure(unique.ErrorCode!, unique.ErrorMessage!);
        }

        var saved = await repository.AddAsync(city, cancellationToken);

        return saved.IsSuccess
            ? Result<Guid>.Success(city.Id)
            : Result<Guid>.Failure(saved.ErrorCode!, saved.ErrorMessage!);
    }

    public async Task<Result> UpdateAsync(Guid id, UpdateCityDto dto, CancellationToken cancellationToken)
    {
        var city = await repository.GetForUpdateAsync(id, cancellationToken);
        if (city is null)
        {
            return Result.Failure(CityErrors.NotFound, CityErrors.NotFoundMessage);
        }

        var updated = city.Update(dto.Code, dto.Name);
        if (updated.IsFailure)
        {
            return updated;
        }

        var unique = await CheckUniqueAsync(city, excludeId: id, cancellationToken);

        return unique.IsFailure
            ? unique
            : await repository.UpdateAsync(city, dto.RowVersion, cancellationToken);
    }

    public Task<Result> DeleteAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken) =>
        usageLock.RunAsync(() => DeleteLockedAsync(id, rowVersion, cancellationToken), cancellationToken);

    private async Task<Result> DeleteLockedAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken)
    {
        var city = await repository.GetForUpdateAsync(id, cancellationToken);
        if (city is null)
        {
            return Result.Failure(CityErrors.NotFound, CityErrors.NotFoundMessage);
        }

        return await repository.HasSitesAsync(id, cancellationToken)
            ? Result.Failure(CityErrors.HasSites, CityErrors.HasSitesMessage)
            : await repository.DeleteAsync(city, rowVersion, cancellationToken);
    }

    /// <summary>Friendly early checks; the filtered unique indexes are still the real guarantee.</summary>
    private async Task<Result> CheckUniqueAsync(CityEntity city, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (await repository.CodeExistsAsync(city.Code, excludeId, cancellationToken))
        {
            return Result.Failure(CityErrors.DuplicateCode, CityErrors.DuplicateCodeMessage);
        }

        return await repository.NameExistsAsync(city.Name, excludeId, cancellationToken)
            ? Result.Failure(CityErrors.DuplicateName, CityErrors.DuplicateNameMessage)
            : Result.Success();
    }
}
