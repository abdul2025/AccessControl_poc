using System.Net;
using AccessControl.Application.Features.ScpProvisioning.DTOs;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Results;
using AccessControl.Infrastructure.Aero.Commands;
using HID.Aero.ScpdNet.Wrapper;
using Microsoft.Extensions.Logging;

namespace AccessControl.Infrastructure.Aero.Driver;

/// <summary>An IP Server controller the driver connects to: its record, channel and the 1013 address string.</summary>
/// <param name="IsIdentityOnly">
/// An available controller (no record yet; <paramref name="ScpId"/> is its row): only its ID report is read, then the
/// connection is removed.
/// </param>
public sealed record IpServerConnection(
    Guid ScpId, short ScpNumber, string Name, short ChannelId, string Host, int Port, string CommString, bool IsIdentityOnly);

/// <summary>
/// IP Server controllers in the driver (spec §5.4; docs/plans/step-4e-ip-server-connections.md). Each one gets its own
/// channel and an SCP whose number is the record's number:
/// <c>12 → 1013 → 1116 / 1107 / 1105 → 207</c> to connect, <c>208 → 015 → 014</c> to remove. After 207 the driver
/// keeps redialling the controller every <c>timer2</c> milliseconds of command 12 by itself.
/// Channel numbers are kept in memory for this driver run only. An available controller (no record yet) is connected
/// without 1116 / 1107 / 1105 and under a temporary number (<see cref="NextFreeIdentityNumber"/>).
/// </summary>
public sealed partial class IpServerConnections(
    AeroDriver driver,
    AeroCommandWriter writer,
    ILogger<IpServerConnections> logger)
{
    /// <summary>1013 <c>nCommAccess</c>: 4 = TCP/IP connect to remote, +256 = transactions off until 303 (SDK §3.3.1, §5.11).</summary>
    private const short CommAccessTransactionsDisabled = 4 + 256;

    /// <summary>Highest SCP ID the driver accepts (SDK §14.11).</summary>
    private const int MaxDriverScpId = 16383;

    private const short RetriesBeforeOffline = 3;
    private const int PollDelayMilliseconds = 5000;
    private const int OfflineTimeMilliseconds = 15000;

    // Array sizes of the wrapper structures (HIDAeroWrap64 4.7.1.32): ByValArray fields must have exactly this length.
    private const int CommStringLength = 128;
    private const int PasswordLength = 16;
    private const int ShortCommStringLength = 32;

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, IpServerConnection> _connections = [];

    public IReadOnlyList<IpServerConnection> Current
    {
        get
        {
            lock (_gate)
            {
                return [.. _connections.Values];
            }
        }
    }

    /// <summary>The IP Server connection whose SCP (= driver ID) is <paramref name="scpNumber"/>; null for IP Client sessions.</summary>
    public IpServerConnection? FindByScpNumber(int scpNumber)
    {
        lock (_gate)
        {
            return _connections.Values.FirstOrDefault(item => item.ScpNumber == scpNumber);
        }
    }

    /// <summary>
    /// A free SCP number for reading an available controller's identity: above the record numbers and above the range
    /// command 19 gives IP Client controllers, so it collides with neither. <c>null</c> when none is left.
    /// </summary>
    public short? NextFreeIdentityNumber()
    {
        lock (_gate)
        {
            if (driver.Current is not { } current)
            {
                return null;  // the driver is stopping or not started
            }

            var used = _connections.Values.Select(item => (int)item.ScpNumber).ToHashSet();
            for (var number = current.Values.IpClientIdRangeHigh + 1; number <= MaxDriverScpId; number++)
            {
                if (!used.Contains(number))
                {
                    return (short)number;
                }
            }

            return null;
        }
    }

    /// <summary>12 → 1013 → 1116 / 1107 / 1105 → 207. A failed driver command removes what was created before it.</summary>
    public Result<IpServerConnection> Connect(IpServerTargetDto target)
    {
        lock (_gate)
        {
            if (!driver.IsStarted)
            {
                return Failure("the HID driver is not started");
            }

            if (_connections.ContainsKey(target.ScpId))
            {
                return Failure("it is already connected");
            }

            if (_connections.Values.Any(item => item.ScpNumber == target.ScpNumber))
            {
                return Failure($"SCP {target.ScpNumber} is already used by another IP Server controller");
            }

            var commString = CommString(target.Host, target.Port);
            if (commString.Length >= CommStringLength)
            {
                return Failure($"the address '{commString}' is longer than the {CommStringLength - 1} characters command 1013 allows");
            }

            if (NextFreeChannel() is not { } channelId)
            {
                return Failure($"all {driver.Values.MaxChannels - 1} IP Server channels are in use (command 11 nPorts)");
            }

            var settings = driver.Values;
            var steps = 0;
            try
            {
                AeroDriver.Post(AeroCommand.CreateChannel, new CC_CHANNEL
                {
                    nChannelId = channelId,
                    cType = (short)settings.IpServerChannelType,
                    cPort = DriverCommandFixedValues.IpServerPort,
                    baud_rate = DriverCommandFixedValues.BaudRate,
                    timer1 = settings.ReplyTimeoutMilliseconds,
                    timer2 = settings.RetryIntervalMilliseconds,
                    cModemId = null!,
                    cRTSMode = DriverCommandFixedValues.RtsMode,
                });
                steps = 1;

                AeroDriver.Post(AeroCommand.CreateScp, new CC_NEWSCP_LN
                {
                    nSCPId = target.ScpNumber,
                    address = 0,
                    nCommAccess = CommAccessTransactionsDisabled,
                    e_max = RetriesBeforeOffline,
                    poll_delay = PollDelayMilliseconds,
                    cCommString = Chars(commString, CommStringLength),
                    cPswdString = Chars(string.Empty, PasswordLength),
                    offline_time = OfflineTimeMilliseconds,
                    nAltPortEnable = 0,
                    nAltPortCommAccess = 0,
                    nAltPortE_max = 0,
                    nAltPortPoll_delay = 0,
                    cAltPortCommString = Chars(string.Empty, CommStringLength),
                });
                steps = 2;
            }
            catch (InvalidOperationException exception)
            {
                if (steps == 1)
                {
                    TryPost(AeroCommand.DeleteChannel, DeleteChannelPayload(channelId), target.ScpNumber);
                }

                return Failure(exception.Message);
            }

            // Pre-connect (SDK §5.11): the controller is not online yet, so these may fail; they let the driver decode
            // its transactions. They are sent again after the ID report (ControllerAcceptance.Accept).
            // An available controller gets none of them: nothing may be configured before it has a record.
            if (target.Allocation is { } allocation)
            {
                PreConnect(target.ScpNumber, allocation);
            }

            try
            {
                AeroDriver.Post(AeroCommand.AttachScp, new CC_ATTACHSCP { nSCPId = target.ScpNumber, nChannelId = channelId, nToAltPort = 0 });
            }
            catch (InvalidOperationException exception)
            {
                TryPost(AeroCommand.DeleteScp, DeleteScpPayload(target.ScpNumber), target.ScpNumber);
                TryPost(AeroCommand.DeleteChannel, DeleteChannelPayload(channelId), target.ScpNumber);
                return Failure(exception.Message);
            }

            var connection = new IpServerConnection(target.ScpId, target.ScpNumber, target.Name, channelId, target.Host, target.Port, commString,
                IsIdentityOnly: target.Allocation is null);
            _connections[target.ScpId] = connection;
            LogConnecting(logger, target.ScpNumber, target.Name, commString, channelId, settings.IpServerChannelType);
            return Result<IpServerConnection>.Success(connection);
        }

        Result<IpServerConnection> Failure(string reason) =>
            Result<IpServerConnection>.Failure("Aero.IpServerConnect", $"SCP {target.ScpNumber} '{target.Name}' was not connected: {reason}.");
    }

    /// <summary>208 → 015 → 014. The connection is forgotten even when the driver refuses one of them (logged).</summary>
    public IpServerConnection? Disconnect(Guid scpId)
    {
        lock (_gate)
        {
            if (!_connections.Remove(scpId, out var connection))
            {
                return null;
            }

            if (driver.IsStarted)
            {
                TryPost(AeroCommand.DetachScp, new CC_ATTACHSCP { nSCPId = connection.ScpNumber, nChannelId = connection.ChannelId, nToAltPort = 0 },
                    connection.ScpNumber);
                TryPost(AeroCommand.DeleteScp, DeleteScpPayload(connection.ScpNumber), connection.ScpNumber);
                TryPost(AeroCommand.DeleteChannel, DeleteChannelPayload(connection.ChannelId), connection.ScpNumber);
            }

            LogDisconnected(logger, connection.ScpNumber, connection.Name, connection.ChannelId);
            return connection;
        }
    }

    /// <summary>At driver stop: 203 closes every channel, so only the bookkeeping is cleared.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _connections.Clear();
        }
    }

    /// <summary>
    /// The 1013 <c>cCommString</c> (SDK §3.3): an IP address, with <c>.port</c> appended when the port is not 3001; a
    /// host name, with <c>:port</c> appended.
    /// </summary>
    public static string CommString(string host, int port)
    {
        const int defaultPort = 3001;
        if (IPAddress.TryParse(host, out var address))
        {
            var text = address.ToString();
            return port == defaultPort ? text : $"{text}.{port}";
        }

        return port == defaultPort ? host : $"{host}:{port}";
    }

    private void PreConnect(short scp, SnapshotAllocation allocation)
    {
        (AeroCommand Command, IConfigCommand Payload)[] sequence =
        [
            (AeroCommand.DaylightSavingTimeConfiguration, ControllerSessionCommands.NoDaylightSaving(scp)),
            (AeroCommand.ScpDeviceSpecification,
                ControllerSessionCommands.DeviceSpecification(scp, allocation.Transactions, allocation.GmtOffsetSeconds)),
            (AeroCommand.AccessDatabaseSpecification,
                ControllerSessionCommands.AccessDatabaseSpecification(scp, allocation.Cards, allocation.AccessLevelsPerCard, allocation.EffectivePinDigits)),
        ];

        foreach (var (command, payload) in sequence)
        {
            var posted = writer.Post(scp, command, payload);
            if (posted.IsFailure)
            {
                LogPreConnectNotQueued(logger, scp, command.Describe(), posted.ErrorMessage!);
            }
        }
    }

    /// <summary>
    /// The lowest unused channel number from 1. <c>nPorts</c> limits how many channels exist (one is the listener), not
    /// their numbers (SDK §3.2; tested 2026-12-19), so <c>null</c> means that many are in use.
    /// </summary>
    private short? NextFreeChannel()
    {
        if (_connections.Count >= driver.Values.MaxChannels - 1)
        {
            return null;
        }

        var used = _connections.Values.Select(item => (int)item.ChannelId).Append(driver.Values.ChannelId).ToHashSet();
        var channel = 1;
        while (used.Contains(channel))
        {
            channel++;
        }

        return (short)channel;
    }

    private void TryPost(AeroCommand command, IConfigCommand payload, short scpNumber)
    {
        try
        {
            AeroDriver.Post(command, payload);
        }
        catch (InvalidOperationException exception)
        {
            LogCleanupFailed(logger, scpNumber, command.Describe(), exception.Message);
        }
    }

    private static CC_CHANNEL DeleteChannelPayload(short channelId) => new()
    {
        nChannelId = channelId,
        cModemId = null!,
    };

    private static CC_NEWSCP DeleteScpPayload(short scpNumber) => new()
    {
        nSCPId = scpNumber,
        cCommString = Chars(string.Empty, ShortCommStringLength),
        cPswdString = Chars(string.Empty, PasswordLength),
        cAltPortCommString = Chars(string.Empty, ShortCommStringLength),
    };

    /// <summary>A null-padded array of exactly <paramref name="length"/> characters (the wrapper marshals it by value).</summary>
    private static char[] Chars(string value, int length)
    {
        var chars = new char[length];
        value.CopyTo(0, chars, 0, Math.Min(value.Length, length - 1));
        return chars;
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "SCP {ScpNumber} '{Name}': IP Server connection created — 12 (channel {ChannelId}, cType {ChannelType}), 1013 \"{CommString}\", 207 attach; the driver now dials the controller.")]
    private static partial void LogConnecting(ILogger logger, short scpNumber, string name, string commString, short channelId, int channelType);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {ScpNumber} '{Name}': IP Server connection removed (208 / 015 / 014, channel {ChannelId}).")]
    private static partial void LogDisconnected(ILogger logger, short scpNumber, string name, short channelId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SCP {ScpNumber}: pre-connect {Command} was not queued: {Reason}")]
    private static partial void LogPreConnectNotQueued(ILogger logger, short scpNumber, string command, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SCP {ScpNumber}: {Command} was refused while removing the IP Server connection: {Reason}")]
    private static partial void LogCleanupFailed(ILogger logger, short scpNumber, string command, string reason);
}
