using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.DriverSettings.Ports;

public interface IDriverSettingsRepository
{
    Task<DriverStateDto?> GetStateAsync(CancellationToken cancellationToken);

    /// <summary>Stores the settings and heartbeat time, and clears a previous stop time.</summary>
    Task SaveRunningAsync(DriverStartedDto started, DateTimeOffset heartbeatAtUtc, CancellationToken cancellationToken);

    Task SaveStoppedAsync(DateTimeOffset stoppedAtUtc, CancellationToken cancellationToken);

    /// <summary>The saved 11 / 19 / 12 values, or <c>null</c> while none are saved.</summary>
    Task<SavedDriverSettingsDto?> GetSettingsAsync(CancellationToken cancellationToken);

    /// <summary>The saved row, tracked for an update; <c>null</c> while none is saved.</summary>
    Task<Domain.Entities.DriverSettings?> GetSettingsForUpdateAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Counts the places needed out of the limits of command 11. A pending controller that has a record is counted once, as
    /// the record.
    /// </summary>
    /// <param name="pendingSeenSinceUtc">
    /// Pending and rejected IP Client controllers last seen before this are left out (<see cref="DriverUsage.PendingSeenWindow"/>).
    /// </param>
    Task<DriverUsage> GetUsageAsync(DateTimeOffset pendingSeenSinceUtc, CancellationToken cancellationToken);

    /// <summary>Adds the first row; a concurrent first save is reported as a concurrency conflict.</summary>
    Task<Result> AddSettingsAsync(Domain.Entities.DriverSettings settings, CancellationToken cancellationToken);

    Task<Result> UpdateSettingsAsync(Domain.Entities.DriverSettings settings, byte[] expectedRowVersion, CancellationToken cancellationToken);
}
