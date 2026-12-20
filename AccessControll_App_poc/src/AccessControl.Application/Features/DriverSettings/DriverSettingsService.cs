using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Application.Features.DriverSettings.Interfaces;
using AccessControl.Application.Features.DriverSettings.Ports;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Application.Features.DriverSettings;

/// <summary>
/// Driver start commands 11 / 19 / 12 (spec §5.3): saved here by a user, read by the Gateway when it starts. Each form
/// changes one command; the whole set is checked on every save, because 19 and 12 depend on 11.
/// </summary>
public sealed class DriverSettingsService(IDriverSettingsRepository repository, TimeProvider timeProvider) : IDriverSettingsService
{
    public Task<DriverStateDto?> GetStateAsync(CancellationToken cancellationToken) =>
        repository.GetStateAsync(cancellationToken);

    public Task ReportRunningAsync(DriverStartedDto started, CancellationToken cancellationToken) =>
        repository.SaveRunningAsync(started, timeProvider.GetUtcNow(), cancellationToken);

    public Task ReportStoppedAsync(CancellationToken cancellationToken) =>
        repository.SaveStoppedAsync(timeProvider.GetUtcNow(), cancellationToken);

    public async Task<DriverSettingsDto> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var usage = await GetUsageAsync(cancellationToken);
        return await repository.GetSettingsAsync(cancellationToken) is { } saved
            ? new DriverSettingsDto(
                saved.Values, saved.Saved, saved.Version, saved.UpdatedAtUtc ?? saved.CreatedAtUtc, saved.UpdatedBy ?? saved.CreatedBy,
                saved.RowVersion, usage)
            : new DriverSettingsDto(DriverCommandValues.Suggested, DriverCommandsSavedDto.None, null, null, null, null, usage);
    }

    public async Task<Result<DriverStartValuesDto>> GetStartValuesAsync(CancellationToken cancellationToken)
    {
        if (await repository.GetSettingsAsync(cancellationToken) is not { } saved)
        {
            return Result<DriverStartValuesDto>.Failure(DriverSettingsErrors.NotConfigured, DriverSettingsErrors.NoRecordMessage);
        }

        if (!saved.Saved.IsComplete)
        {
            return Result<DriverStartValuesDto>.Failure(
                DriverSettingsErrors.NotConfigured, DriverSettingsErrors.MissingCommandsMessage(saved.Saved.Missing));
        }

        // Every save was checked; a row changed by hand in SQL was not, so check again before anything is sent.
        return saved.Values.Validate() is { } invalid
            ? Result<DriverStartValuesDto>.Failure(DriverSettingsErrors.Validation, DriverSettingsErrors.InvalidMessage(saved.Version, invalid))
            : Result<DriverStartValuesDto>.Success(new DriverStartValuesDto(saved.Values, saved.Version));
    }

    /// <summary>Refuses limits the existing controllers do not fit in: some could not connect after the next Gateway start.</summary>
    public async Task<Result> SaveSystemAsync(DriverSystemDto system, byte[]? rowVersion, CancellationToken cancellationToken)
    {
        var usage = await GetUsageAsync(cancellationToken);
        if (usage.FindExceededLimit(system.MaxChannels, system.MaxControllers) is { } exceeded)
        {
            return Result.Failure(DriverSettingsErrors.Validation, $"{exceeded} Enter a higher limit.");
        }

        return await SaveAsync(
            DriverStartCommand.System,
            values => values with { MaxChannels = system.MaxChannels, MaxControllers = system.MaxControllers },
            rowVersion,
            cancellationToken);
    }

    public Task<Result> SaveIdAssignmentAsync(DriverIdAssignmentDto assignment, byte[]? rowVersion, CancellationToken cancellationToken) =>
        SaveAsync(
            DriverStartCommand.IdAssignment,
            values => values with
            {
                AssignmentFlags = assignment.AssignmentFlags,
                IpClientIdRangeLow = assignment.RangeLow,
                IpClientIdRangeHigh = assignment.RangeHigh,
            },
            rowVersion,
            cancellationToken);

    public Task<Result> SaveChannelAsync(DriverChannelDto channel, byte[]? rowVersion, CancellationToken cancellationToken) =>
        SaveAsync(
            DriverStartCommand.CreateChannel,
            values => values with
            {
                ChannelId = channel.ChannelId,
                ChannelType = channel.ChannelType,
                Port = channel.Port,
                ReplyTimeoutMilliseconds = channel.ReplyTimeoutMilliseconds,
                RetryIntervalMilliseconds = channel.RetryIntervalMilliseconds,
                IpServerChannelType = channel.IpServerChannelType,
            },
            rowVersion,
            cancellationToken);

    private Task<DriverUsage> GetUsageAsync(CancellationToken cancellationToken) =>
        repository.GetUsageAsync(timeProvider.GetUtcNow() - DriverUsage.PendingSeenWindow, cancellationToken);

    /// <summary>Changes one command's values on top of the others (saved, or suggested before the first save).</summary>
    private async Task<Result> SaveAsync(
        DriverStartCommand command,
        Func<DriverCommandValues, DriverCommandValues> change,
        byte[]? rowVersion,
        CancellationToken cancellationToken)
    {
        var settings = await repository.GetSettingsForUpdateAsync(cancellationToken);

        // The form carries a row version exactly when a row existed as it opened; otherwise someone else saved (or removed) it.
        if (settings is null != rowVersion is null)
        {
            return Result.Failure(DriverSettingsErrors.ConcurrencyConflict, DriverSettingsErrors.ConcurrencyConflictMessage);
        }

        if (settings is null)
        {
            var created = Domain.Entities.DriverSettings.Create(command, change(DriverCommandValues.Suggested));
            return created.IsSuccess
                ? await repository.AddSettingsAsync(created.Value!, cancellationToken)
                : Result.Failure(created.ErrorCode!, created.ErrorMessage!);
        }

        var saved = settings.Save(command, change(settings.Values));
        return saved.IsSuccess ? await repository.UpdateSettingsAsync(settings, rowVersion!, cancellationToken) : saved;
    }
}
