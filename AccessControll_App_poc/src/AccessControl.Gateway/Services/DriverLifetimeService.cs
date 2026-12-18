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
/// Registered before <see cref="ReplyProcessingService"/> so it starts first and stops last.
/// </summary>
internal sealed partial class DriverLifetimeService(
    AeroDriver driver,
    AeroMessagePump pump,
    IpServerConnections ipServerConnections,
    IpServerConnectionService ipServers,
    IOptions<AeroOptions> options,
    ILogger<DriverLifetimeService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        driver.Start();
        pump.Start();

        try
        {
            await ipServers.SyncAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogIpServerStartFailed(logger, exception);
        }

        driver.OpenIpClientListener();

        LogStarted(logger, driver.DriverVersion, settings.ChannelId, settings.Port, AeroCodes.IpClientChannelType(settings.ChannelType),
            ipServerConnections.Current.Count, driver.DebugFile);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        // Stop reading first so no reply is processed against a closed driver, then close the channels.
        pump.Stop();
        driver.Stop();
        ipServerConnections.Clear();
        LogStopped(logger);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Reading the IP Server controllers at driver start failed; the IP Client listener opens anyway.")]
    private static partial void LogIpServerStartFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "HID driver {DriverVersion} started: IP Client listener on channel {ChannelId}, TCP {Port}, {ChannelType}; {IpServerCount} IP Server controller(s) being connected; driver debug file {DebugFile}.")]
    private static partial void LogStarted(ILogger logger, string? driverVersion, int channelId, int port, string channelType, int ipServerCount, string? debugFile);

    [LoggerMessage(Level = LogLevel.Information, Message = "HID driver stopped (203): controller channels closed.")]
    private static partial void LogStopped(ILogger logger);
}
