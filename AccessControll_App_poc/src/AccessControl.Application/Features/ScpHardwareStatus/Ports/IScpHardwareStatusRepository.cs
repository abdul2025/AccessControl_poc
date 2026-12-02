using AccessControl.Application.Features.ScpHardwareStatus.DTOs;
using AccessControl.Application.Features.Scps.DTOs;

namespace AccessControl.Application.Features.ScpHardwareStatus.Ports;

public interface IScpHardwareStatusRepository
{
    Task<IReadOnlyList<HardwareStatusTargetDto>> ListOnlineTargetsAsync(CancellationToken cancellationToken);

    Task<Guid?> FindOnlineScpIdAsync(int driverScpId, CancellationToken cancellationToken);

    /// <summary>Inserts or replaces each row keyed by (controller, kind, SIO, number).</summary>
    Task UpsertAsync(Guid scpId, IReadOnlyList<HardwareStateDto> rows, CancellationToken cancellationToken);
}
