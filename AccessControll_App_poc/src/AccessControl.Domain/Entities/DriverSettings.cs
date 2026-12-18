using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Entities;
using AccessControl.Domain.Common.Results;

namespace AccessControl.Domain.Entities;

/// <summary>
/// The driver start commands 11, 19 and 12 as a user saved them on the Web's Gateway driver page (spec §5.3). One row
/// for the installation and the only source of these values: the Gateway reads it when it starts and refuses to start
/// until all three commands were saved. A saved change applies at the next Gateway restart.
/// </summary>
public sealed class DriverSettings : AuditableEntity, IHasDisplayName
{
    public const string ValidationErrorCode = "DriverSettings.Validation";

    private DriverSettings()
    {
    }

    public int MaxChannels { get; private set; }
    public int MaxControllers { get; private set; }
    public int AssignmentFlags { get; private set; }
    public int IpClientIdRangeLow { get; private set; }
    public int IpClientIdRangeHigh { get; private set; }
    public int ChannelId { get; private set; }
    public int ChannelType { get; private set; }
    public int Port { get; private set; }
    public int ReplyTimeoutMilliseconds { get; private set; }
    public int RetryIntervalMilliseconds { get; private set; }
    public int IpServerChannelType { get; private set; }

    /// <summary>A user saved the command's form; until then its values are only suggestions.</summary>
    public bool SystemSaved { get; private set; }
    public bool IdAssignmentSaved { get; private set; }
    public bool ChannelSaved { get; private set; }

    /// <summary>1 when created, +1 on every saved change; the Gateway reports the version it started with.</summary>
    public int Version { get; private set; }

    public string DisplayName => $"Gateway driver settings v{Version}";

    public DriverCommandValues Values => new(
        MaxChannels, MaxControllers, AssignmentFlags, IpClientIdRangeLow, IpClientIdRangeHigh, ChannelId, ChannelType, Port,
        ReplyTimeoutMilliseconds, RetryIntervalMilliseconds, IpServerChannelType);

    /// <summary>The first saved form; the other commands keep the suggested values and stay unsaved.</summary>
    public static Result<DriverSettings> Create(DriverStartCommand command, DriverCommandValues values)
    {
        var settings = new DriverSettings();
        var applied = settings.Save(command, values);
        return applied.IsSuccess
            ? Result<DriverSettings>.Success(settings)
            : Result<DriverSettings>.Failure(applied.ErrorCode!, applied.ErrorMessage!);
    }

    /// <summary>
    /// Saves one command's form. The whole set is checked, because 19 and 12 depend on 11. The version goes up only when
    /// a value changed or the command was saved for the first time.
    /// </summary>
    public Result Save(DriverStartCommand command, DriverCommandValues values)
    {
        if (values.Validate() is { } error)
        {
            return Result.Failure(ValidationErrorCode, error);
        }

        if (values == Values && IsSaved(command))
        {
            return Result.Success();
        }

        MaxChannels = values.MaxChannels;
        MaxControllers = values.MaxControllers;
        AssignmentFlags = values.AssignmentFlags;
        IpClientIdRangeLow = values.IpClientIdRangeLow;
        IpClientIdRangeHigh = values.IpClientIdRangeHigh;
        ChannelId = values.ChannelId;
        ChannelType = values.ChannelType;
        Port = values.Port;
        ReplyTimeoutMilliseconds = values.ReplyTimeoutMilliseconds;
        RetryIntervalMilliseconds = values.RetryIntervalMilliseconds;
        IpServerChannelType = values.IpServerChannelType;

        SystemSaved |= command == DriverStartCommand.System;
        IdAssignmentSaved |= command == DriverStartCommand.IdAssignment;
        ChannelSaved |= command == DriverStartCommand.CreateChannel;
        Version++;
        return Result.Success();
    }

    private bool IsSaved(DriverStartCommand command) => command switch
    {
        DriverStartCommand.System => SystemSaved,
        DriverStartCommand.IdAssignment => IdAssignmentSaved,
        _ => ChannelSaved,
    };
}
