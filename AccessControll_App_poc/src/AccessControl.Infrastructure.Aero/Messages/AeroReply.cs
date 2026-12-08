namespace AccessControl.Infrastructure.Aero.Messages;

/// <summary>
/// A reply from the driver, copied out of the wrapper's <c>SCPReplyMessage</c> so no HID type leaves
/// Infrastructure.Aero. <see cref="ScpNumber"/> is the SCP ID the driver assigned to the connection.
/// </summary>
public abstract record AeroReply(int ScpNumber, DateTimeOffset ReceivedAtUtc);

/// <summary>Driver-local connection status (reply type 2).</summary>
public sealed record CommStatusReply(
    int ScpNumber,
    DateTimeOffset ReceivedAtUtc,
    int ChannelId,
    int Status,
    int ErrorCode,
    int CurrentPrimaryComm,
    int PreviousPrimaryComm) : AeroReply(ScpNumber, ReceivedAtUtc)
{
    public const int StatusOk = 2;

    public bool IsOnline => Status == StatusOk;
}

/// <summary>Controller identity report (reply type 4).</summary>
public sealed record IdReportReply(
    int ScpNumber,
    DateTimeOffset ReceivedAtUtc,
    int DeviceId,
    int DeviceVersion,
    string FirmwareVersion,
    int SerialNumber,
    string MacAddress,
    int ProgrammedScpId,
    DateTimeOffset ControllerClockUtc,
    int CardCapacity,
    int CardsStored,
    int DipSwitchesAtPowerUp,
    int DipSwitchesCurrent,
    int TlsStatus,
    int FirmwareAdvisory,
    int OemCode) : AeroReply(ScpNumber, ReceivedAtUtc);

/// <summary>
/// Delivery status of a posted command (reply type 15); <see cref="Tag"/> matches the posted tag. When the controller
/// refused the command the status carries the NAK (<see cref="NakReason"/>, <see cref="NakDescriptionCode"/>).
/// </summary>
public sealed record CommandStatusReply(
    int ScpNumber,
    DateTimeOffset ReceivedAtUtc,
    int Tag,
    int Status,
    int? NakReason = null,
    int? NakDescriptionCode = null) : AeroReply(ScpNumber, ReceivedAtUtc)
{
    public const int StatusOk = 1;

    public bool IsOk => Status == StatusOk;

    /// <summary>"NAK: Command content error (reason 4, description 12)" or the status name.</summary>
    public string Describe() => IsOk || NakReason is not { } reason
        ? AeroCodes.CommandStatus(Status)
        : $"{AeroCodes.CommandStatus(Status)}: {AeroCodes.NakReason(reason)} (reason {reason}, description {NakDescriptionCode ?? 0})";
}

/// <summary>Remote Memory Storage contents (reply 1851, answer to command 1851): <see cref="Data"/> starts at <see cref="Base"/>.</summary>
public sealed record MemoryReadReply(int ScpNumber, DateTimeOffset ReceivedAtUtc, int Type, int Base, int Size, byte[] Data)
    : AeroReply(ScpNumber, ReceivedAtUtc);

/// <summary>Structure allocations (reply type 20, answer to command 1853), one entry per requested structure type.</summary>
public sealed record StructureStatusReply(int ScpNumber, DateTimeOffset ReceivedAtUtc, IReadOnlyList<StructureStatus> Structures)
    : AeroReply(ScpNumber, ReceivedAtUtc);

/// <summary>SDK 1853 reply entry: for most types <see cref="Records"/> is the number allocated.</summary>
public sealed record StructureStatus(short StructureType, int Records, int RecordSize, int Active);

/// <summary>Command rejected by the controller (reply type 3).</summary>
public sealed record NakReply(int ScpNumber, DateTimeOffset ReceivedAtUtc, int Reason, int Data, int DescriptionCode, string CommandBytes)
    : AeroReply(ScpNumber, ReceivedAtUtc);

/// <summary>
/// Controller event (reply type 7); notation [TransactionType:TransactionCode] as in SDK §11.10. <see cref="Card"/> is set
/// for card reads (3:x, 5:x, 6:x and their 52 / 64-bit variants). <see cref="DetailJson"/> is the type's own body as the
/// wrapper reports it (field names unchanged), for every type that has one (<see cref="TransactionDetailMapper"/>).
/// </summary>
public sealed record TransactionReply(
    int ScpNumber,
    DateTimeOffset ReceivedAtUtc,
    int SerialNumber,
    DateTimeOffset OccurredAtUtc,
    int SourceType,
    int SourceNumber,
    int TransactionType,
    int TransactionCode,
    CardTransactionData? Card = null,
    string? DetailJson = null) : AeroReply(ScpNumber, ReceivedAtUtc)
{
    /// <summary>The wrapper's name for the type (<c>tranTypeCoSDoor</c> …); null for a type the wrapper does not know.</summary>
    public string? TransactionTypeName => AeroCodes.TransactionTypeName(TransactionType);
}

/// <summary>
/// Transaction log status (reply type 6, SDK §11.14): the controller's buffer — capacity, the oldest, last reported and
/// last logged transaction — and whether reporting is disabled (until 303).
/// </summary>
public sealed record TransactionLogStatusReply(
    int ScpNumber,
    DateTimeOffset ReceivedAtUtc,
    int Capacity,
    int Oldest,
    int LastReported,
    int LastLogged,
    bool ReportingDisabled) : AeroReply(ScpNumber, ReceivedAtUtc);

/// <summary>
/// The card part of a card transaction (SDK §11.10.4–11.10.7), as reported:
/// <list type="bullet">
/// <item>raw read: <see cref="BitCount"/> + <see cref="Bits"/> (first bit = 0x80 of byte 0);</item>
/// <item>formatted read: <see cref="FormatNumber"/> (bits 0–6 format, bit 7 reverse read, 127 = PIN only), card number,
/// and for the "card full" types facility and issue code.</item>
/// </list>
/// </summary>
public sealed record CardTransactionData(
    short? BitCount,
    byte[]? Bits,
    short? FormatNumber,
    long? FacilityCode,
    long? CardNumber,
    long? IssueCode);

/// <summary>
/// SIO status (reply type 9, answer to 404). <see cref="CommStatus"/> is a TypeSioComm code (5 = online); the rest is
/// valid only while the board is online. Point and reader arrays hold TypeCoS-encoded status bytes, already cut to the
/// counts the board reported.
/// </summary>
public sealed record SioStatusReply(
    int ScpNumber,
    DateTimeOffset ReceivedAtUtc,
    short SioNumber,
    short CommStatus,
    short CabinetTamperStatus,
    short PowerStatus,
    IReadOnlyList<short> InputStatus,
    IReadOnlyList<short> OutputStatus,
    IReadOnlyList<short> ReaderStatus) : AeroReply(ScpNumber, ReceivedAtUtc)
{
    public const short Online = 5;

    public bool IsOnline => CommStatus == Online;
}

/// <summary>ACR status (reply type 12, answer to 407). Mode 0 = the ACR is not configured.</summary>
public sealed record AcrStatusReply(
    int ScpNumber,
    DateTimeOffset ReceivedAtUtc,
    short AcrNumber,
    short Mode,
    short ReaderStatus,
    short StrikeStatus,
    short DoorStatus,
    short AccessPointStatus) : AeroReply(ScpNumber, ReceivedAtUtc);

/// <summary>
/// Any reply type the Gateway does not interpret yet (status replies, web config …). <see cref="DetailJson"/> is the
/// matching wrapper body when the reply type has one (<see cref="OtherReplyBodies"/>), so nothing is lost.
/// </summary>
public sealed record OtherReply(int ScpNumber, DateTimeOffset ReceivedAtUtc, int ReplyType, string? DetailJson = null)
    : AeroReply(ScpNumber, ReceivedAtUtc);
