using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Application.Features.DriverSettings.Ports;
using Microsoft.EntityFrameworkCore;

namespace AccessControl.Infrastructure.Persistence.Features.DriverSettings;

internal sealed class DriverSettingsRepository(AccessControlDbContext dbContext) : IDriverSettingsRepository
{
    public Task<DriverStateDto?> GetStateAsync(CancellationToken cancellationToken) =>
        dbContext.Set<GatewayDriverStateRecord>()
            .AsNoTracking()
            .Where(state => state.Id == GatewayDriverStateRecord.SingletonId)
            .Select(state => new DriverStateDto(
                new DriverStartedDto(
                    state.DriverVersion,
                    state.GatewayHost,
                    state.GatewayAddresses,
                    state.StartedAtUtc,
                    state.MaxControllers,
                    state.IpClientIdRangeLow,
                    state.IpClientIdRangeHigh,
                    state.ChannelId,
                    state.ChannelType,
                    state.ChannelSecurity,
                    state.Port,
                    state.ReplyTimeoutMilliseconds,
                    state.RetryIntervalMilliseconds),
                state.LastHeartbeatAtUtc,
                state.StoppedAtUtc))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task SaveRunningAsync(DriverStartedDto started, DateTimeOffset heartbeatAtUtc, CancellationToken cancellationToken)
    {
        var states = dbContext.Set<GatewayDriverStateRecord>();
        var state = await states.SingleOrDefaultAsync(record => record.Id == GatewayDriverStateRecord.SingletonId, cancellationToken);
        if (state is null)
        {
            state = new GatewayDriverStateRecord { Id = GatewayDriverStateRecord.SingletonId };
            states.Add(state);
        }

        state.DriverVersion = Truncate(started.DriverVersion, GatewayDriverStateRecord.DriverVersionMaxLength);
        state.GatewayHost = Truncate(started.GatewayHost, GatewayDriverStateRecord.GatewayHostMaxLength);
        state.GatewayAddresses = Truncate(started.GatewayAddresses, GatewayDriverStateRecord.GatewayAddressesMaxLength);
        state.StartedAtUtc = started.StartedAtUtc;
        state.LastHeartbeatAtUtc = heartbeatAtUtc;
        state.StoppedAtUtc = null;
        state.MaxControllers = started.MaxControllers;
        state.IpClientIdRangeLow = started.IpClientIdRangeLow;
        state.IpClientIdRangeHigh = started.IpClientIdRangeHigh;
        state.ChannelId = started.ChannelId;
        state.ChannelType = started.ChannelType;
        state.ChannelSecurity = Truncate(started.ChannelSecurity, GatewayDriverStateRecord.ChannelSecurityMaxLength);
        state.Port = started.Port;
        state.ReplyTimeoutMilliseconds = started.ReplyTimeoutMilliseconds;
        state.RetryIntervalMilliseconds = started.RetryIntervalMilliseconds;

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task SaveStoppedAsync(DateTimeOffset stoppedAtUtc, CancellationToken cancellationToken) =>
        dbContext.Set<GatewayDriverStateRecord>()
            .Where(state => state.Id == GatewayDriverStateRecord.SingletonId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(state => state.StoppedAtUtc, stoppedAtUtc)
                    .SetProperty(state => state.LastHeartbeatAtUtc, stoppedAtUtc),
                cancellationToken);

    private static string Truncate(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];
}
