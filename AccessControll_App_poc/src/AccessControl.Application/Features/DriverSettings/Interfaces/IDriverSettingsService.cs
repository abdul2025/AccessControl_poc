using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.DriverSettings.Interfaces;

/// <summary>
/// The Gateway driver: the values it started with (reported by the Gateway) and the driver start commands 11 / 19 / 12
/// a user saves on the Web (spec §5.3). Saved values apply when the Gateway restarts.
/// </summary>
public interface IDriverSettingsService
{
    /// <summary>The last reported state, or <c>null</c> when the Gateway has never started against this database.</summary>
    Task<DriverStateDto?> GetStateAsync(CancellationToken cancellationToken);

    /// <summary>Gateway only: the driver runs with these settings (called at start and as a heartbeat).</summary>
    Task ReportRunningAsync(DriverStartedDto started, CancellationToken cancellationToken);

    /// <summary>Gateway only: the driver was shut down normally.</summary>
    Task ReportStoppedAsync(CancellationToken cancellationToken);

    /// <summary>Web: the values to edit (suggested ones for what is not saved yet) and which commands are saved.</summary>
    Task<DriverSettingsDto> GetSettingsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Gateway only: the saved values to start the driver with. Fails, with a message that says what to do, when no
    /// record exists, a command was not saved yet, or the record breaks a rule: the Gateway must not start then.
    /// </summary>
    Task<Result<DriverStartValuesDto>> GetStartValuesAsync(CancellationToken cancellationToken);

    /// <summary>Saves command 11.</summary>
    /// <param name="rowVersion">The row version the form was opened with; <c>null</c> when no row existed yet.</param>
    Task<Result> SaveSystemAsync(DriverSystemDto system, byte[]? rowVersion, CancellationToken cancellationToken);

    /// <summary>Saves command 19.</summary>
    Task<Result> SaveIdAssignmentAsync(DriverIdAssignmentDto assignment, byte[]? rowVersion, CancellationToken cancellationToken);

    /// <summary>Saves command 12.</summary>
    Task<Result> SaveChannelAsync(DriverChannelDto channel, byte[]? rowVersion, CancellationToken cancellationToken);
}
