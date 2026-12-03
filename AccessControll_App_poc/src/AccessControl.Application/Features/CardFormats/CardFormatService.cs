using AccessControl.Application.Features.CardFormats.DTOs;
using AccessControl.Application.Features.CardFormats.Interfaces;
using AccessControl.Application.Features.CardFormats.Ports;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;

namespace AccessControl.Application.Features.CardFormats;

/// <summary>
/// Card formats are configuration: a change reaches a controller with its next published version (spec §3.7 rule 1),
/// where the compiler sends 1102 and sets every ACR's <c>cd_format</c>. A removed format's number is cleared on the
/// controller (1102 function_id 0) and becomes free for a new format.
/// </summary>
public sealed class CardFormatService(ICardFormatRepository repository) : ICardFormatService
{
    public Task<IReadOnlyList<CardFormatDto>> ListAsync(CancellationToken cancellationToken) => repository.ListAsync(cancellationToken);

    public async Task<Result<CardFormatDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(id, cancellationToken) is { } format
            ? Result<CardFormatDto>.Success(format)
            : Result<CardFormatDto>.Failure(CardFormatErrors.NotFound, CardFormatErrors.NotFoundMessage);

    public async Task<short?> GetNextFreeNumberAsync(CancellationToken cancellationToken)
    {
        var used = (await repository.ListUsedNumbersAsync(cancellationToken)).ToHashSet();
        for (var number = CardFormat.MinNumber; number <= CardFormat.MaxNumber; number++)
        {
            if (!used.Contains(number))
            {
                return number;
            }
        }

        return null;
    }

    public async Task<Result<Guid>> CreateAsync(CardFormatWriteDto dto, CancellationToken cancellationToken)
    {
        if (await GetNextFreeNumberAsync(cancellationToken) is not { } number)
        {
            return Result<Guid>.Failure(CardFormatErrors.NoFreeNumber, CardFormatErrors.NoFreeNumberMessage);
        }

        var created = CardFormat.Create(number, dto.Name, dto.FacilityCode, dto.Offset, dto.Flags, dto.Layout);
        if (created.IsFailure)
        {
            return Result<Guid>.Failure(created.ErrorCode!, created.ErrorMessage!);
        }

        var format = created.Value!;
        if (await repository.NameExistsAsync(format.Name, excludeId: null, cancellationToken))
        {
            return Result<Guid>.Failure(CardFormatErrors.DuplicateName, CardFormatErrors.DuplicateNameMessage);
        }

        var saved = await repository.AddAsync(format, cancellationToken);
        return saved.IsSuccess
            ? Result<Guid>.Success(format.Id)
            : Result<Guid>.Failure(saved.ErrorCode!, saved.ErrorMessage!);
    }

    public async Task<Result> UpdateAsync(Guid id, CardFormatWriteDto dto, byte[] rowVersion, CancellationToken cancellationToken)
    {
        if (await repository.GetForUpdateAsync(id, cancellationToken) is not { } format)
        {
            return Result.Failure(CardFormatErrors.NotFound, CardFormatErrors.NotFoundMessage);
        }

        var updated = format.Update(dto.Name, dto.FacilityCode, dto.Offset, dto.Flags, dto.Layout);
        if (updated.IsFailure)
        {
            return updated;
        }

        if (await repository.NameExistsAsync(format.Name, id, cancellationToken))
        {
            return Result.Failure(CardFormatErrors.DuplicateName, CardFormatErrors.DuplicateNameMessage);
        }

        return await repository.UpdateAsync(format, rowVersion, cancellationToken);
    }

    public async Task<Result> DeleteAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken) =>
        await repository.GetForUpdateAsync(id, cancellationToken) is { } format
            ? await repository.DeleteAsync(format, rowVersion, cancellationToken)
            : Result.Failure(CardFormatErrors.NotFound, CardFormatErrors.NotFoundMessage);
}
