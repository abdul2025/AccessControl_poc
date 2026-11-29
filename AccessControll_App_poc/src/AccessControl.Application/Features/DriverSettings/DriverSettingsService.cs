using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Application.Features.DriverSettings.Interfaces;
using AccessControl.Application.Features.DriverSettings.Ports;

namespace AccessControl.Application.Features.DriverSettings;

public sealed class DriverSettingsService(IDriverSettingsRepository repository, TimeProvider timeProvider) : IDriverSettingsService
{
    public Task<DriverStateDto?> GetStateAsync(CancellationToken cancellationToken) =>
        repository.GetStateAsync(cancellationToken);

    public Task ReportRunningAsync(DriverStartedDto started, CancellationToken cancellationToken) =>
        repository.SaveRunningAsync(started, timeProvider.GetUtcNow(), cancellationToken);

    public Task ReportStoppedAsync(CancellationToken cancellationToken) =>
        repository.SaveStoppedAsync(timeProvider.GetUtcNow(), cancellationToken);
}
