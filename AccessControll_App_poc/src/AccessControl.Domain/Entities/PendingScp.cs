using AccessControl.Domain.Common.Entities;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Domain.Entities;

/// <summary>
/// A physical controller that is on no controller record yet — an "available controller" (spec §5.0, §3.7 rule 4).
/// <list type="bullet">
/// <item>IP Client: it called the Gateway. It is not accepted: the driver drops it after ~15 s and it calls back, so
/// <see cref="LastSeenAtUtc"/> stays fresh while it is on the network.</item>
/// <item>IP Server: a user entered its address. The Gateway connects once to read its ID report (serial, model …) and
/// disconnects again; until it answers the row has no serial and <see cref="IsConnecting"/> is true.</item>
/// </list>
/// Every controller record is created from one of these; nothing is configured on the controller before that.
/// </summary>
/// <remarks>
/// No row version: the Gateway refreshes the identity on every call-in, and a user's Reject must not fail because of
/// that. Both writes are last-wins on unrelated fields.
/// </remarks>
public sealed class PendingScp : BaseEntity
{
    public const int DeviceNameMaxLength = 50;
    public const int FirmwareMaxLength = 20;
    public const int MacMaxLength = 17;
    public const int ConnectionErrorMaxLength = 200;
    public const string ValidationErrorCode = "PendingScp.Validation";

    private PendingScp()
    {
    }

    /// <summary>From the ID report; <c>null</c> only for an IP Server controller that has not answered yet.</summary>
    public int? SerialNumber { get; private set; }

    public ConnectionMode ConnectionMode { get; private set; }

    /// <summary>IP Server only: where the Gateway reaches the controller.</summary>
    public string? IpAddress { get; private set; }

    public int? Port { get; private set; }

    /// <summary>IP Server only: the Gateway is (re)connecting to read the ID report.</summary>
    public bool IsConnecting { get; private set; }

    /// <summary>IP Server only: why the last attempt got no answer; the driver keeps retrying.</summary>
    public string? LastConnectionError { get; private set; }

    /// <summary>Device ID from the ID report and its name (e.g. 4 = "X1100C").</summary>
    public int DeviceId { get; private set; }

    public string DeviceName { get; private set; } = null!;
    public string FirmwareVersion { get; private set; } = null!;
    public string MacAddress { get; private set; } = null!;

    /// <summary>The SCP ID stored in the controller (factory default 1; set by command 318).</summary>
    public int ReportedScpId { get; private set; }

    /// <summary>The SCP ID the driver gave this connection (≥ 10000 when the stored one was taken — command 19).</summary>
    public int DriverScpId { get; private set; }

    /// <summary>ID report <c>device_ver</c>: hardware version.</summary>
    public int DeviceVersion { get; private set; }

    /// <summary>ID report <c>dip_switch_pwrup</c>: DIP switches read at power-up, bit 0 = switch 1.</summary>
    public int DipSwitchesAtPowerUp { get; private set; }

    /// <summary>ID report <c>dip_switch_current</c>: DIP switches now, bit 0 = switch 1.</summary>
    public int DipSwitchesCurrent { get; private set; }

    /// <summary>ID report <c>tls_status</c>: 0x01 = TLS available, 0x02 = TLS enabled.</summary>
    public int TlsStatus { get; private set; }

    /// <summary>ID report <c>db_max</c>: card database size.</summary>
    public int CardCapacity { get; private set; }

    /// <summary>ID report <c>db_active</c>: cards stored — non-zero means the controller already holds a database.</summary>
    public int CardsStored { get; private set; }

    /// <summary>Controller clock (<c>e_sec</c>) minus Gateway time when the report arrived; positive = controller ahead.</summary>
    public double ClockOffsetSeconds { get; private set; }

    public DateTimeOffset FirstSeenAtUtc { get; private set; }
    public DateTimeOffset LastSeenAtUtc { get; private set; }
    public PendingScpStatus Status { get; private set; }

    public bool IsRejected => Status == PendingScpStatus.Rejected;

    public static PendingScp Create(int serialNumber, ControllerIdentity identity, DateTimeOffset seenAtUtc)
    {
        var pending = new PendingScp
        {
            SerialNumber = serialNumber,
            FirstSeenAtUtc = seenAtUtc,
            Status = PendingScpStatus.Pending,
        };
        pending.RecordSeen(identity, seenAtUtc);
        return pending;
    }

    /// <summary>An IP Server controller to connect to; its identity follows with <see cref="RecordAnswered"/>.</summary>
    public static Result<PendingScp> CreateIpServer(string? ipAddress, int? port, DateTimeOffset nowUtc)
    {
        var host = NormalizeHost(ipAddress);
        if (host.Length is 0 or > Scp.HostMaxLength || !Scp.IsValidHost(host))
        {
            return Result<PendingScp>.Failure(ValidationErrorCode, "Enter a valid IP address or host name.");
        }

        var effectivePort = port ?? Scp.DefaultPort;
        if (effectivePort is < 1 or > 65535)
        {
            return Result<PendingScp>.Failure(ValidationErrorCode, "Port must be between 1 and 65535.");
        }

        return Result<PendingScp>.Success(new PendingScp
        {
            ConnectionMode = ConnectionMode.IpServer,
            IpAddress = host,
            Port = effectivePort,
            IsConnecting = true,
            DeviceName = string.Empty,
            FirmwareVersion = string.Empty,
            MacAddress = string.Empty,
            FirstSeenAtUtc = nowUtc,
            LastSeenAtUtc = nowUtc,
            Status = PendingScpStatus.Pending,
        });
    }

    public static string NormalizeHost(string? ipAddress) => (ipAddress ?? string.Empty).Trim();

    /// <summary>
    /// The IP Server controller at this address sent its ID report. Also used on the row that already carries the serial
    /// (it was known before under another address, or as IP Client): connecting to it on purpose lists it again.
    /// </summary>
    public void RecordAnswered(int serialNumber, string ipAddress, int port, ControllerIdentity identity, DateTimeOffset seenAtUtc)
    {
        SerialNumber = serialNumber;
        ApplyIdentity(identity, seenAtUtc);
        ConnectionMode = ConnectionMode.IpServer;
        IpAddress = ipAddress;
        Port = port;
        IsConnecting = false;
        LastConnectionError = null;
        Status = PendingScpStatus.Pending;
    }

    public void RecordNoAnswer(string reason)
    {
        if (IsConnecting)
        {
            LastConnectionError = Truncate(reason, ConnectionErrorMaxLength);
        }
    }

    /// <summary>Connect once more and read the ID report again (IP Server only).</summary>
    public Result Reconnect()
    {
        if (ConnectionMode != ConnectionMode.IpServer)
        {
            return Result.Failure(ValidationErrorCode, "An IP Client controller calls the Gateway by itself.");
        }

        IsConnecting = true;
        LastConnectionError = null;
        return Result.Success();
    }

    /// <summary>The controller called in (IP Client); its identity may have changed (e.g. a firmware update).</summary>
    public void RecordSeen(ControllerIdentity identity, DateTimeOffset seenAtUtc)
    {
        ApplyIdentity(identity, seenAtUtc);

        // It calls the Gateway, so it is IP Client now, whatever address it was reached at before.
        ConnectionMode = ConnectionMode.IpClient;
        IpAddress = null;
        Port = null;
        IsConnecting = false;
        LastConnectionError = null;
    }

    private void ApplyIdentity(ControllerIdentity identity, DateTimeOffset seenAtUtc)
    {
        DeviceId = identity.DeviceId;
        DeviceName = Truncate(identity.DeviceName, DeviceNameMaxLength);
        FirmwareVersion = Truncate(identity.FirmwareVersion, FirmwareMaxLength);
        MacAddress = Truncate(identity.MacAddress, MacMaxLength);
        ReportedScpId = identity.ReportedScpId;
        DriverScpId = identity.DriverScpId;
        DeviceVersion = identity.DeviceVersion;
        DipSwitchesAtPowerUp = identity.DipSwitchesAtPowerUp;
        DipSwitchesCurrent = identity.DipSwitchesCurrent;
        TlsStatus = identity.TlsStatus;
        CardCapacity = identity.CardCapacity;
        CardsStored = identity.CardsStored;
        ClockOffsetSeconds = identity.ClockOffsetSeconds;
        LastSeenAtUtc = seenAtUtc;
    }

    public Result Reject()
    {
        Status = PendingScpStatus.Rejected;
        return Result.Success();
    }

    public Result Restore()
    {
        Status = PendingScpStatus.Pending;
        return Result.Success();
    }

    private static string Truncate(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];
}

/// <summary>What a controller's ID report says about it (spec §5.5), independent of the HID wrapper.</summary>
public sealed record ControllerIdentity(
    int DeviceId,
    string DeviceName,
    string FirmwareVersion,
    string MacAddress,
    int ReportedScpId,
    int DriverScpId,
    int DeviceVersion,
    int DipSwitchesAtPowerUp,
    int DipSwitchesCurrent,
    int TlsStatus,
    int CardCapacity,
    int CardsStored,
    double ClockOffsetSeconds);
