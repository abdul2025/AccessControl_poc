using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Application.Features.DriverSettings.Interfaces;
using AccessControl.Domain.Common.Results;
using AccessControl.Infrastructure.Aero;
using AccessControl.Infrastructure.Aero.Driver;
using AccessControl.Infrastructure.Aero.Messages;

namespace AccessControl.Gateway.Services;

/// <summary>
/// Starts the HID Aero driver and its message loop with the host and shuts both down (203) when the host stops.
/// Start order (spec §5.0 rule 5; step 4e): 11 → 19 → the IP Server controllers (12 / 1013 / 207 per record) → 12 IP
/// Client listener, so the IP Server SCP numbers are reserved before any controller can call in. The 11 / 19 / 12 values
/// are the ones saved on the Web's Gateway driver page, read once here (spec §5.3). They have no other source: when the
/// record is missing, incomplete, invalid or cannot be read, the Gateway logs what to do and does not start. A driver
/// failure throws, which stops the host with the reason in the log (fail fast); a database failure while reading the
/// IP Server records does not — the listener opens and <see cref="IpServerConnectionService"/> connects them on its next
/// pass. Registered before <see cref="ReplyProcessingService"/> so it starts first and stops last.
/// </summary>
internal sealed partial class DriverLifetimeService(
    AeroDriver driver,
    AeroMessagePump pump,
    IpServerConnections ipServerConnections,
    IpServerConnectionService ipServers,
    IServiceScopeFactory scopeFactory,
    ILogger<DriverLifetimeService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var start = await ReadStartSettingsAsync(cancellationToken);
        driver.Start(start);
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

        var values = start.Values;
        LogStarted(logger, driver.DriverVersion, start.Version, values.ChannelId, values.Port, AeroCodes.IpClientChannelType(values.ChannelType),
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

    /// <summary>The saved settings, or a refusal to start. Runs before the driver is loaded, so nothing was sent yet.</summary>
    private async Task<DriverStartSettings> ReadStartSettingsAsync(CancellationToken cancellationToken)
    {
        Result<DriverStartValuesDto> saved;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            saved = await scope.ServiceProvider.GetRequiredService<IDriverSettingsService>().GetStartValuesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            const string unreadable = "The driver settings could not be read from the database. Check that SQL Server runs, the connection string is right and the migrations are applied, then start the Gateway again.";
            LogNotStarted(logger, exception, unreadable);
            throw new DriverNotConfiguredException(unreadable, exception);
        }

        if (saved.IsFailure)
        {
            LogNotStarted(logger, null, saved.ErrorMessage!);
            throw new DriverNotConfiguredException(saved.ErrorMessage!);
        }

        return new DriverStartSettings(saved.Value!.Values, saved.Value.Version);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Reading the IP Server controllers at driver start failed; the IP Client listener opens anyway.")]
    private static partial void LogIpServerStartFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Critical, Message = "THE GATEWAY DID NOT START. {Reason}")]
    private static partial void LogNotStarted(ILogger logger, Exception? exception, string reason);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "HID driver {DriverVersion} started with saved settings v{Version}: IP Client listener on channel {ChannelId}, TCP {Port}, {ChannelType}; {IpServerCount} IP Server controller(s) being connected; driver debug file {DebugFile}.")]
    private static partial void LogStarted(ILogger logger, string? driverVersion, int version, int channelId, int port, string channelType, int ipServerCount, string? debugFile);

    [LoggerMessage(Level = LogLevel.Information, Message = "HID driver stopped (203): controller channels closed.")]
    private static partial void LogStopped(ILogger logger);
}
