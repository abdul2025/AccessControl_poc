using AccessControl.Application.Features.ScpHardwareStatus.DTOs;
using AccessControl.Application.Features.ScpHardwareStatus.Interfaces;
using AccessControl.Application.Features.ScpHardwareStatus.Ports;
using AccessControl.Application.Features.Scps.DTOs;

namespace AccessControl.Application.Features.ScpHardwareStatus;

public sealed class ScpHardwareStatusService(IScpHardwareStatusRepository repository) : IScpHardwareStatusService
{
    public Task<IReadOnlyList<HardwareStatusTargetDto>> ListTargetsAsync(CancellationToken cancellationToken) =>
        repository.ListOnlineTargetsAsync(cancellationToken);

    public async Task<bool> RecordAsync(int driverScpId, IReadOnlyList<HardwareStateDto> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0 || await repository.FindOnlineScpIdAsync(driverScpId, cancellationToken) is not { } scpId)
        {
            return false;
        }

        await repository.UpsertAsync(scpId, rows, cancellationToken);
        return true;
    }
}
