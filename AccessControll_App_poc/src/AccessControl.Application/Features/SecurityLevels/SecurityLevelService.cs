using AccessControl.Application.Features.Locations.Ports;
using AccessControl.Application.Features.SecurityLevels.DTOs;
using AccessControl.Application.Features.SecurityLevels.Interfaces;
using AccessControl.Application.Features.SecurityLevels.Ports;
using AccessControl.Domain.Common.Results;
using SecurityLevelEntity = AccessControl.Domain.Entities.SecurityLevel;

namespace AccessControl.Application.Features.SecurityLevels;

public sealed class SecurityLevelService(ISecurityLevelRepository repository, ILocationUsageLock usageLock) : ISecurityLevelService
{
    public async Task<Result<IReadOnlyList<SecurityLevelDto>>> ListAsync(CancellationToken cancellationToken) =>
        Result<IReadOnlyList<SecurityLevelDto>>.Success(await repository.ListAsync(cancellationToken));

    public async Task<Result<SecurityLevelDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var level = await repository.GetByIdAsync(id, cancellationToken);

        return level is null
            ? Result<SecurityLevelDto>.Failure(SecurityLevelErrors.NotFound, SecurityLevelErrors.NotFoundMessage)
            : Result<SecurityLevelDto>.Success(level);
    }

    public async Task<Result<Guid>> CreateAsync(CreateSecurityLevelDto dto, CancellationToken cancellationToken)
    {
        var rank = await repository.GetHighestRankAsync(cancellationToken) + 1;
        var created = SecurityLevelEntity.Create(dto.Code, dto.Name, rank, dto.ReviewMonths, dto.OwnerMustApprove, dto.Description);
        if (created.IsFailure)
        {
            return Result<Guid>.Failure(created.ErrorCode!, created.ErrorMessage!);
        }

        var level = created.Value!;
        var unique = await CheckUniqueAsync(level, excludeId: null, cancellationToken);
        if (unique.IsFailure)
        {
            return Result<Guid>.Failure(unique.ErrorCode!, unique.ErrorMessage!);
        }

        var saved = await repository.AddAsync(level, cancellationToken);

        return saved.IsSuccess
            ? Result<Guid>.Success(level.Id)
            : Result<Guid>.Failure(saved.ErrorCode!, saved.ErrorMessage!);
    }

    public async Task<Result> UpdateAsync(Guid id, UpdateSecurityLevelDto dto, CancellationToken cancellationToken)
    {
        var level = await repository.GetForUpdateAsync(id, cancellationToken);
        if (level is null)
        {
            return Result.Failure(SecurityLevelErrors.NotFound, SecurityLevelErrors.NotFoundMessage);
        }

        var updated = level.Update(dto.Code, dto.Name, dto.ReviewMonths, dto.OwnerMustApprove, dto.Description);
        if (updated.IsFailure)
        {
            return updated;
        }

        var unique = await CheckUniqueAsync(level, excludeId: id, cancellationToken);

        return unique.IsFailure
            ? unique
            : await repository.UpdateAsync(level, dto.RowVersion, cancellationToken);
    }

    public async Task<Result> MoveAsync(Guid id, bool higher, CancellationToken cancellationToken)
    {
        var levels = await repository.ListForUpdateAsync(cancellationToken);
        var index = levels.FindIndex(level => level.Id == id);
        if (index < 0)
        {
            return Result.Failure(SecurityLevelErrors.NotFound, SecurityLevelErrors.NotFoundMessage);
        }

        var target = higher ? index + 1 : index - 1;
        if (target < 0 || target >= levels.Count)
        {
            return Result.Success();   // already the lowest or highest
        }

        (levels[index], levels[target]) = (levels[target], levels[index]);

        // Renumbering all of them also closes gaps left by deleted levels.
        for (var position = 0; position < levels.Count; position++)
        {
            levels[position].SetRank(position + 1);
        }

        return await repository.SaveAsync(cancellationToken);
    }

    public Task<Result> DeleteAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken) =>
        usageLock.RunAsync(() => DeleteLockedAsync(id, rowVersion, cancellationToken), cancellationToken);

    private async Task<Result> DeleteLockedAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken)
    {
        var level = await repository.GetForUpdateAsync(id, cancellationToken);
        if (level is null)
        {
            return Result.Failure(SecurityLevelErrors.NotFound, SecurityLevelErrors.NotFoundMessage);
        }

        return await repository.IsInUseAsync(id, cancellationToken)
            ? Result.Failure(SecurityLevelErrors.InUse, SecurityLevelErrors.InUseMessage)
            : await repository.DeleteAsync(level, rowVersion, cancellationToken);
    }

    /// <summary>Friendly early checks; the filtered unique indexes are still the real guarantee.</summary>
    private async Task<Result> CheckUniqueAsync(SecurityLevelEntity level, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (await repository.CodeExistsAsync(level.Code, excludeId, cancellationToken))
        {
            return Result.Failure(SecurityLevelErrors.DuplicateCode, SecurityLevelErrors.DuplicateCodeMessage);
        }

        return await repository.NameExistsAsync(level.Name, excludeId, cancellationToken)
            ? Result.Failure(SecurityLevelErrors.DuplicateName, SecurityLevelErrors.DuplicateNameMessage)
            : Result.Success();
    }
}
