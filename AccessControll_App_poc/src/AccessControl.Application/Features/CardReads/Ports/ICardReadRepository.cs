using AccessControl.Application.Features.CardReads.DTOs;
using AccessControl.Domain.Entities;

namespace AccessControl.Application.Features.CardReads.Ports;

/// <summary>A stored read before decoding: <see cref="CardReadListItemDto"/> without the layout matches.</summary>
public sealed record StoredCardReadDto(long Id, Guid ScpId, string ScpName, short ScpNumber, string? AccessPointName, CardReadDto Read);

/// <summary>A simulated read the controller accepted (command status OK): when and where it was sent, and its card.</summary>
public sealed record SentSimulatedReadDto(Guid ScpId, short AcrNumber, DateTimeOffset SentAtUtc, SimulatedCard Card);

public interface ICardReadRepository
{
    /// <summary>The controller accepted and online under this driver SCP ID, if any.</summary>
    Task<Guid?> FindOnlineScpIdAsync(int driverScpId, CancellationToken cancellationToken);

    /// <summary>Inserts the read unless the same controller already reported it (same serial number and time).</summary>
    Task AddIfNewAsync(Guid scpId, CardReadDto read, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoredCardReadDto>> ListRecentAsync(Guid? scpId, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<CardReadScpOptionDto>> ListScpOptionsAsync(CancellationToken cancellationToken);

    /// <summary>Simulated reads (342 / 331) of these controllers the controller accepted, sent at or after <paramref name="sinceUtc"/>.</summary>
    Task<IReadOnlyList<SentSimulatedReadDto>> ListSimulatedReadsAsync(
        IReadOnlyCollection<Guid> scpIds,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken);
}
