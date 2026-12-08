using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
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
            string.Empty,  // read on every heartbeat below
            startedAtUtc,
            settings.MaxControllers,
            settings.IpClientIdRangeLow,
            settings.IpClientIdRangeHigh,
            settings.ChannelId,
            settings.ChannelType,
            AeroCodes.IpClientChannelType(settings.ChannelType),
            settings.Port,
            settings.ReplyTimeoutMilliseconds,
            settings.RetryIntervalMilliseconds,
            driver.Sdk);

        using var timer = new PeriodicTimer(DriverStateDto.HeartbeatInterval);
        do
        {
            try
            {
                // The addresses are re-read on every heartbeat (unlike the driver values, fixed per start), so a new
                // DHCP lease or a changed network adapter shows on the Web page within one heartbeat.
                var current = started with { GatewayAddresses = LocalIpv4Addresses() };
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IDriverSettingsService>().ReportRunningAsync(current, stoppingToken);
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

    /// <summary>
    /// The IPv4 addresses controllers can reach this machine on: every network adapter that is up, except loopback and
    /// tunnels. Command 12 takes only a port (<c>cPort</c>, SDK §5.3), no local address, so the IP Client listener is
    /// assumed to accept on all of them (HID does not say; confirm on the bench); the controller's Host IP must be one.
    /// </summary>
    private static string LocalIpv4Addresses()
    {
        try
        {
            var addresses = NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up
                    && adapter.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
                .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses)
                .Select(unicast => unicast.Address)
                .Where(address => address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address))
                .Select(address => address.ToString())
                .Distinct();
            return string.Join(", ", addresses);
        }
        catch (NetworkInformationException)
        {
            return string.Empty;  // shown as "not reported"; the driver itself is unaffected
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
