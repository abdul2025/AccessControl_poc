using AccessControl.Domain.Common.Entities;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Domain.Entities;

/// <summary>
/// A physical controller that called the Gateway (IP Client) with a serial no controller record carries — an
/// "available controller" (spec §5.0, §3.7 rule 4). It is not accepted: the driver drops it after ~15 s and it calls
/// back, so <see cref="LastSeenAtUtc"/> stays fresh while it is on the network. A user creates a controller from it or
/// links it to an existing one (the serial goes onto the record), or rejects it.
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

    private PendingScp()
    {
    }

    public int SerialNumber { get; private set; }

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

    /// <summary>The controller called in again; its identity may have changed (e.g. a firmware update).</summary>
    public void RecordSeen(ControllerIdentity identity, DateTimeOffset seenAtUtc)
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
