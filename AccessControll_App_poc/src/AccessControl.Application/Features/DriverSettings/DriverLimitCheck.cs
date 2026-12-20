using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Application.Features.DriverSettings.Ports;
using AccessControl.Domain.Catalog;

namespace AccessControl.Application.Features.DriverSettings;

/// <summary>
/// Whether the HID driver has a place for one more controller (command 11, spec §5.3). Used wherever a user adds a
/// controller, so the same rule applies to a controller record and to an IP Server address that is being contacted.
/// </summary>
public sealed class DriverLimitCheck(IDriverSettingsRepository repository, TimeProvider timeProvider)
{
    /// <summary>
    /// The limit that would be exceeded once <paramref name="change"/> is saved, or <c>null</c> when everything fits. A
    /// running Gateway keeps the limits it started with; otherwise the saved ones apply at its next start. Before command
    /// 11 is saved there is nothing to compare with: controllers may be set up first.
    /// </summary>
    /// <param name="change">What the action adds to or moves in the current usage.</param>
    public async Task<string?> FindExceededLimitAsync(Func<DriverUsage, DriverUsage> change, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (await FindLimitsAsync(now, cancellationToken) is not { } limits)
        {
            return null;
        }

        var usage = await repository.GetUsageAsync(now - DriverUsage.PendingSeenWindow, cancellationToken);
        return change(usage).FindExceededLimit(limits.MaxChannels, limits.MaxControllers);
    }

    private async Task<DriverCommandValues?> FindLimitsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await repository.GetStateAsync(cancellationToken) is { } state && state.RunStateAt(now) == DriverRunState.Running)
        {
            return state.Started.Values;
        }

        return await repository.GetSettingsAsync(cancellationToken) is { } saved && saved.Saved.Includes(DriverStartCommand.System)
            ? saved.Values
            : null;
    }
}
