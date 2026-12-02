using AccessControl.Application.Features.ScpHardwareStatus.DTOs;
using AccessControl.Application.Features.Scps.DTOs;

namespace AccessControl.Application.Features.ScpHardwareStatus.Interfaces;

/// <summary>
/// Gateway-only: live hardware state (spec §8.3, step 4c). The Gateway asks online controllers for SIO (404) and ACR
/// (407) status and stores the codes as reported; the Web reads them through the controller workspace.
/// </summary>
public interface IScpHardwareStatusService
{
    Task<IReadOnlyList<HardwareStatusTargetDto>> ListTargetsAsync(CancellationToken cancellationToken);

    /// <summary>Stores rows for the controller online under <paramref name="driverScpId"/>; false when none is.</summary>
    Task<bool> RecordAsync(int driverScpId, IReadOnlyList<HardwareStateDto> rows, CancellationToken cancellationToken);
}
