using AccessControl.Application.Features.DriverSettings.DTOs;

namespace AccessControl.Application.Features.DriverSettings.Interfaces;

/// <summary>
/// The Gateway driver's settings as the Gateway started it. Read-only for the Web: the values are changed in the
/// Gateway's appsettings.json and take effect when the Gateway restarts.
/// </summary>
public interface IDriverSettingsService
{
    /// <summary>The last reported state, or <c>null</c> when the Gateway has never started against this database.</summary>
    Task<DriverStateDto?> GetStateAsync(CancellationToken cancellationToken);

    /// <summary>Gateway only: the driver runs with these settings (called at start and as a heartbeat).</summary>
    Task ReportRunningAsync(DriverStartedDto started, CancellationToken cancellationToken);

    /// <summary>Gateway only: the driver was shut down normally.</summary>
    Task ReportStoppedAsync(CancellationToken cancellationToken);
}
