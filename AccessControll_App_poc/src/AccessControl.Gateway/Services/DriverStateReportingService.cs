using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Application.Features.DriverSettings.Interfaces;
using AccessControl.Infrastructure.Aero;
using AccessControl.Infrastructure.Aero.Driver;
using AccessControl.Infrastructure.Aero.Messages;
using Microsoft.Extensions.Options;

namespace AccessControl.Gateway.Services;

/// <summary>
/// Reports the settings the driver was started with (commands 11, 19, 12 from appsettings.json, section <c>Aero</c>)
/// so the Web can show them on its Gateway driver page, refreshes a heartbeat while the Gateway runs, and records a
/// normal shutdown. Registered after <see cref="DriverLifetimeService"/>, so the driver is started before the first
/// report and the stop is recorded before the driver shuts down.
/// </summary>
internal sealed partial class DriverStateReportingService(
    IServiceScopeFactory scopeFactory,
    AeroDriver driver,
    IOptions<AeroOptions> options,
    ILogger<DriverStateReportingService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (driver.StartedAtUtc is not { } startedAtUtc)
        {
            return;  // the driver did not start; the host is already stopping with the reason in the log
        }

        var settings = options.Value;
        var started = new DriverStartedDto(
            driver.DriverVersion ?? "unknown",
            Environment.MachineName,
            startedAtUtc,
            settings.MaxControllers,
            settings.IpClientIdRangeLow,
            settings.IpClientIdRangeHigh,
            settings.ChannelId,
            settings.ChannelType,
            AeroCodes.IpClientChannelType(settings.ChannelType),
            settings.Port,
            settings.ReplyTimeoutMilliseconds,
            settings.RetryIntervalMilliseconds);

        using var timer = new PeriodicTimer(DriverStateDto.HeartbeatInterval);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IDriverSettingsService>().ReportRunningAsync(started, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // E.g. the database is unreachable: the driver keeps running; the next heartbeat tries again.
                LogReportFailed(logger, exception);
            }
        }
        while (await WaitForNextTickAsync(timer, stoppingToken));
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (driver.StartedAtUtc is null)
        {
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IDriverSettingsService>().ReportStoppedAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            // Best effort: without it the Web shows "not responding" once the heartbeat is older than the window.
            LogReportFailed(logger, exception);
        }
    }

    private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;  // host is stopping
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The driver state could not be reported to the database.")]
    private static partial void LogReportFailed(ILogger logger, Exception exception);
}
