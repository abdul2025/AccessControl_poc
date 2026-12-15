using AccessControl.Infrastructure.Aero;
using AccessControl.Infrastructure.Aero.Driver;
using AccessControl.Infrastructure.Aero.Messages;
using Microsoft.Extensions.Options;

namespace AccessControl.Gateway.Services;

/// <summary>
/// Starts the HID Aero driver and its message loop with the host and shuts both down (203) when the host stops.
/// Start order (spec §5.0 rule 5; step 4e): 11 → 19 → the IP Server controllers (12 / 1013 / 207 per record) → 12 IP
/// Client listener, so the IP Server SCP numbers are reserved before any controller can call in. A driver failure
/// throws, which stops the host with the reason in the log (fail fast); a database failure while reading the IP Server
/// records does not — the listener opens and <see cref="IpServerConnectionService"/> connects them on its next pass.
/// Registered before <see cref="ReplyProcessingService"/> so it starts first and stops last. Each start, failed start and
/// stop is also a row of the controller activity log (<see cref="ActivityRecorder"/>).
/// </summary>
internal sealed partial class DriverLifetimeService(
    AeroDriver driver,
    AeroMessagePump pump,
    IpServerConnections ipServerConnections,
    IpServerConnectionService ipServers,
    ActivityRecorder activity,
    IOptions<AeroOptions> options,
    ILogger<DriverLifetimeService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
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

        try
        {
            await ipServers.SyncAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogIpServerStartFailed(logger, exception);
            activity.OnDriverLifecycle(
                $"IP Server controllers could not be read at start ({exception.GetType().Name}); they are connected within 10 s once the database answers.",
                isProblem: true);
        }

        try
        {
            driver.OpenIpClientListener();
        }
        catch (Exception exception)
        {
            activity.OnDriverLifecycle($"HID driver failed to open the IP Client listener: {exception.Message}", isProblem: true,
                new { Error = exception.GetType().Name, exception.Message });
            throw;
        }

        var ipServerCount = ipServerConnections.Current.Count;
        activity.OnDriverLifecycle(
            $"HID driver {driver.DriverVersion} started: IP Client listener on channel {settings.ChannelId}, TCP {settings.Port}, " +
            $"{AeroCodes.IpClientChannelType(settings.ChannelType)}; {ipServerCount} IP Server controller(s) being connected" +
            $"{(driver.DebugFile is { } file ? $"; driver debug file {file}" : "")}.",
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
                settings.IpServerChannelType,
                settings.IpServerRetryIntervalMilliseconds,
                IpServerControllers = ipServerCount,
                DebugFile = driver.DebugFile,
                driver.Sdk,
            });
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        // Stop reading first so no reply is processed against a closed driver, then close the channels.
        pump.Stop();
        driver.Stop();
        ipServerConnections.Clear();
        activity.OnDriverLifecycle("HID driver stopped (203): controller channels closed.", isProblem: false);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Reading the IP Server controllers at driver start failed; the IP Client listener opens anyway.")]
    private static partial void LogIpServerStartFailed(ILogger logger, Exception exception);
}
