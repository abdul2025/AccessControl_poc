using AccessControl.Application.Features.CardFormats.DTOs;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.CardFormats.Interfaces;

public interface ICardFormatService
{
    /// <summary>Every format, by number (at most 8).</summary>
    Task<IReadOnlyList<CardFormatDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<CardFormatDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The number the next format would get; null when all 8 are in use.</summary>
    Task<short?> GetNextFreeNumberAsync(CancellationToken cancellationToken);

    Task<Result<Guid>> CreateAsync(CardFormatWriteDto dto, CancellationToken cancellationToken);

    Task<Result> UpdateAsync(Guid id, CardFormatWriteDto dto, byte[] rowVersion, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, byte[] rowVersion, CancellationToken cancellationToken);
}
