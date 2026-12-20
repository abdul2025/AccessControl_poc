using AccessControl.Application.Features.DriverSettings;
using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Application.Features.DriverSettings.Ports;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Settings = AccessControl.Domain.Entities.DriverSettings;

namespace AccessControl.Infrastructure.Persistence.Features.DriverSettings;

internal sealed class DriverSettingsRepository(AccessControlDbContext dbContext) : IDriverSettingsRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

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
                    new DriverCommandValues(
                        state.MaxChannels,
                        state.MaxControllers,
                        state.AssignmentFlags,
                        state.IpClientIdRangeLow,
                        state.IpClientIdRangeHigh,
                        state.ChannelId,
                        state.ChannelType,
                        state.Port,
                        state.ReplyTimeoutMilliseconds,
                        state.RetryIntervalMilliseconds,
                        state.IpServerChannelType),
                    state.ChannelSecurity,
                    state.SdkVersion == null && state.SdkDriverFileVersion == null && state.SdkWrapperAssemblyVersion == null
                        ? null
                        : new DriverSdkDto(
                            state.SdkVersion,
                            state.SdkDriverPath,
                            state.SdkDriverFileVersion,
                            state.SdkDriverProductVersion,
                            state.SdkWrapperPath,
                            state.SdkWrapperFileVersion,
                            state.SdkWrapperAssemblyVersion),
                    state.AppliedSettingsVersion),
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
        var values = started.Values;
        state.MaxChannels = values.MaxChannels;
        state.MaxControllers = values.MaxControllers;
        state.AssignmentFlags = values.AssignmentFlags;
        state.IpClientIdRangeLow = values.IpClientIdRangeLow;
        state.IpClientIdRangeHigh = values.IpClientIdRangeHigh;
        state.ChannelId = values.ChannelId;
        state.ChannelType = values.ChannelType;
        state.ChannelSecurity = Truncate(started.ChannelSecurity, GatewayDriverStateRecord.ChannelSecurityMaxLength);
        state.Port = values.Port;
        state.ReplyTimeoutMilliseconds = values.ReplyTimeoutMilliseconds;
        state.RetryIntervalMilliseconds = values.RetryIntervalMilliseconds;
        state.IpServerChannelType = values.IpServerChannelType;
        state.AppliedSettingsVersion = started.AppliedSettingsVersion;

        var sdk = started.Sdk;
        state.SdkVersion = Cut(sdk?.SdkVersion, GatewayDriverStateRecord.SdkVersionMaxLength);
        state.SdkDriverPath = Cut(sdk?.DriverPath, GatewayDriverStateRecord.SdkPathMaxLength);
        state.SdkDriverFileVersion = Cut(sdk?.DriverFileVersion, GatewayDriverStateRecord.SdkVersionMaxLength);
        state.SdkDriverProductVersion = Cut(sdk?.DriverProductVersion, GatewayDriverStateRecord.SdkProductVersionMaxLength);
        state.SdkWrapperPath = Cut(sdk?.WrapperPath, GatewayDriverStateRecord.SdkPathMaxLength);
        state.SdkWrapperFileVersion = Cut(sdk?.WrapperFileVersion, GatewayDriverStateRecord.SdkVersionMaxLength);
        state.SdkWrapperAssemblyVersion = Cut(sdk?.WrapperAssemblyVersion, GatewayDriverStateRecord.SdkVersionMaxLength);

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

    public Task<SavedDriverSettingsDto?> GetSettingsAsync(CancellationToken cancellationToken) =>
        dbContext.Set<Settings>()
            .AsNoTracking()
            .Select(settings => new SavedDriverSettingsDto(
                new DriverCommandValues(
                    settings.MaxChannels,
                    settings.MaxControllers,
                    settings.AssignmentFlags,
                    settings.IpClientIdRangeLow,
                    settings.IpClientIdRangeHigh,
                    settings.ChannelId,
                    settings.ChannelType,
                    settings.Port,
                    settings.ReplyTimeoutMilliseconds,
                    settings.RetryIntervalMilliseconds,
                    settings.IpServerChannelType),
                new DriverCommandsSavedDto(settings.SystemSaved, settings.IdAssignmentSaved, settings.ChannelSaved),
                settings.Version,
                settings.CreatedAtUtc,
                settings.CreatedBy,
                settings.UpdatedAtUtc,
                settings.UpdatedBy,
                EF.Property<byte[]>(settings, AccessControlDbContext.RowVersionPropertyName)))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Settings?> GetSettingsForUpdateAsync(CancellationToken cancellationToken) =>
        dbContext.Set<Settings>().SingleOrDefaultAsync(cancellationToken);

    public async Task<DriverUsage> GetUsageAsync(DateTimeOffset pendingSeenSinceUtc, CancellationToken cancellationToken)
    {
        var records = await dbContext.Scps
            .AsNoTracking()
            .GroupBy(scp => scp.ConnectionMode)
            .Select(group => new { Mode = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Mode, group => group.Count, cancellationToken);

        // A pending row stays after its controller got a record (same serial): such a row is counted as the record only.
        // Rejected ones count too: the Gateway ignores them, but they keep calling in. IP Server rows use the same rule as
        // the Gateway: it holds a connection only while IsConnecting.
        var pending = await dbContext.Set<PendingScp>()
            .AsNoTracking()
            .Where(pending => !dbContext.Scps.Any(scp => scp.SerialNumber != null && scp.SerialNumber == pending.SerialNumber))
            .Where(pending => pending.ConnectionMode == ConnectionMode.IpServer
                ? pending.IsConnecting && pending.IpAddress != null
                : pending.LastSeenAtUtc >= pendingSeenSinceUtc)
            .GroupBy(pending => pending.ConnectionMode)
            .Select(group => new { Mode = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Mode, group => group.Count, cancellationToken);

        return new DriverUsage(
            IpClientRecords: records.GetValueOrDefault(ConnectionMode.IpClient),
            IpServerRecords: records.GetValueOrDefault(ConnectionMode.IpServer),
            IpClientPending: pending.GetValueOrDefault(ConnectionMode.IpClient),
            IpServerPending: pending.GetValueOrDefault(ConnectionMode.IpServer));
    }

    public Task<Result> AddSettingsAsync(Settings settings, CancellationToken cancellationToken)
    {
        dbContext.Set<Settings>().Add(settings);
        return SaveSettingsAsync(cancellationToken);
    }

    public Task<Result> UpdateSettingsAsync(Settings settings, byte[] expectedRowVersion, CancellationToken cancellationToken)
    {
        dbContext.Entry(settings).Property(AccessControlDbContext.RowVersionPropertyName).OriginalValue = expectedRowVersion;
        return SaveSettingsAsync(cancellationToken);
    }

    private async Task<Result> SaveSettingsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict();
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
            && sql.Message.Contains(DriverSettingsConfiguration.SingleRowIndexName, StringComparison.Ordinal))
        {
            // Two first saves at once: the other one won.
            return Conflict();
        }
    }

    private static Result Conflict() =>
        Result.Failure(DriverSettingsErrors.ConcurrencyConflict, DriverSettingsErrors.ConcurrencyConflictMessage);

    private static string Truncate(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];

    private static string? Cut(string? value, int maxLength) => value is null ? null : Truncate(value, maxLength);
}
