using AccessControl.Application.Features.CardReads.DTOs;

namespace AccessControl.Application.Features.CardReads.Ports;

/// <summary>A stored read before decoding: <see cref="CardReadListItemDto"/> without the layout matches.</summary>
public sealed record StoredCardReadDto(long Id, Guid ScpId, string ScpName, short ScpNumber, string? AccessPointName, CardReadDto Read);

public interface ICardReadRepository
{
    /// <summary>The controller accepted and online under this driver SCP ID, if any.</summary>
    Task<Guid?> FindOnlineScpIdAsync(int driverScpId, CancellationToken cancellationToken);

    /// <summary>Inserts the read unless the same controller already reported it (same serial number and time).</summary>
    Task AddIfNewAsync(Guid scpId, CardReadDto read, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoredCardReadDto>> ListRecentAsync(Guid? scpId, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<CardReadScpOptionDto>> ListScpOptionsAsync(CancellationToken cancellationToken);
}
