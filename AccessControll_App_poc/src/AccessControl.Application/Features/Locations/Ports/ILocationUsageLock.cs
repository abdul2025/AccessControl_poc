using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.Locations.Ports;

/// <summary>
/// Runs one change at a time among those that use a location and those that delete one. A delete is a soft delete, so no
/// foreign key stops it when someone else starts using the location at the same moment. The work must do its own checks
/// and save inside the lock; nothing is kept when it fails.
/// </summary>
public interface ILocationUsageLock
{
    Task<Result> RunAsync(Func<Task<Result>> work, CancellationToken cancellationToken);

    Task<Result<T>> RunAsync<T>(Func<Task<Result<T>>> work, CancellationToken cancellationToken);
}
