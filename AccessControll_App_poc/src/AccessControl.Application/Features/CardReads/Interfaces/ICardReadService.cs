using AccessControl.Application.Features.CardReads.DTOs;

namespace AccessControl.Application.Features.CardReads.Interfaces;

public interface ICardReadService
{
    /// <summary>
    /// Gateway: stores a card read from the controller connected under <paramref name="driverScpId"/>. False when no
    /// accepted controller is online under that ID. A read already stored (re-reported after a reconnect) is skipped.
    /// </summary>
    Task<bool> RecordAsync(int driverScpId, CardReadDto read, CancellationToken cancellationToken);

    /// <summary>Web: the latest reads, newest first; raw reads come with what each known layout would decode.</summary>
    Task<IReadOnlyList<CardReadListItemDto>> ListRecentAsync(Guid? scpId, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<CardReadScpOptionDto>> ListScpOptionsAsync(CancellationToken cancellationToken);
}
