using AccessControl.Infrastructure.Aero;
using AccessControl.Infrastructure.Aero.Driver;
using AccessControl.Infrastructure.Aero.Messages;
using Microsoft.Extensions.Options;

namespace AccessControl.Gateway.Services;

/// <summary>
/// Starts the HID Aero driver (11, 12) and its message loop with the host and shuts both down (203) when the
/// host stops. A startup failure throws, which stops the host with the reason in the log (fail fast).
/// Registered before <see cref="ReplyProcessingService"/> so it starts first and stops last. Each start, failed start and
/// stop is also a row of the controller activity log (<see cref="ActivityRecorder"/>).
/// </summary>
internal sealed class DriverLifetimeService(
    AeroDriver driver,
    AeroMessagePump pump,
    ActivityRecorder activity,
    IOptions<AeroOptions> options) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        try
        {
            driver.Start();
            pump.Start();
        }
        catch (Exception exception)
        {
            activity.OnDriverLifecycle($"HID driver failed to start: {exception.Message}", isProblem: true,
                new { Error = exception.GetType().Name, exception.Message });
            throw;
        }

        activity.OnDriverLifecycle(
            $"HID driver {driver.DriverVersion} started: IP Client listener on channel {settings.ChannelId}, TCP {settings.Port}, " +
            $"{AeroCodes.IpClientChannelType(settings.ChannelType)}{(driver.DebugFile is { } file ? $"; driver debug file {file}" : "")}.",
            isProblem: false,
            new
            {
                driver.DriverVersion,
                settings.ChannelId,
                settings.ChannelType,
                settings.Port,
                settings.MaxControllers,
                settings.ReplyTimeoutMilliseconds,
                settings.RetryIntervalMilliseconds,
                DebugFile = driver.DebugFile,
                driver.Sdk,
            });
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        // Stop reading first so no reply is processed against a closed driver, then close the channels.
        pump.Stop();
        driver.Stop();
        activity.OnDriverLifecycle("HID driver stopped (203): controller channels closed.", isProblem: false);
        return Task.CompletedTask;
    }
}
