using AccessControl.Application.Features.DriverSettings.DTOs;

namespace AccessControl.Application.Features.DriverSettings.Ports;

public interface IDriverSettingsRepository
{
    Task<DriverStateDto?> GetStateAsync(CancellationToken cancellationToken);

    /// <summary>Stores the settings and heartbeat time, and clears a previous stop time.</summary>
    Task SaveRunningAsync(DriverStartedDto started, DateTimeOffset heartbeatAtUtc, CancellationToken cancellationToken);

    Task SaveStoppedAsync(DateTimeOffset stoppedAtUtc, CancellationToken cancellationToken);
}
