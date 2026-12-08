namespace AccessControl.Infrastructure.Aero.Messages;

/// <summary>Human-readable text for SDK codes, for logs (SDK Specification §11; AeroChat Description.cs).</summary>
public static class AeroCodes
{
    /// <summary>ID report <c>device_id</c>. SDK: 3 = HID Aero; the Getting Started ch. 03 logs show 3 = X1100A, 4 = X1100C.</summary>
    public static string DeviceName(int deviceId) => deviceId switch
    {
        3 => "HID Aero X1100A",
        4 => "HID Aero X1100C",
        _ => $"Device {deviceId}",
    };

    /// <summary>Command 12 <c>cType</c> of an IP Client listener (SDK §5.3; the values <see cref="AeroOptions"/> allows).</summary>
    public static string IpClientChannelType(int channelType) => channelType switch
    {
        7 => "TLS if the controller accepts it",
        263 => "TLS required",
        519 => "TLS if accepted, certificate verified",
        775 => "TLS required, certificate verified",
        1287 => "Mutual TLS",
        _ => $"Channel type {channelType}",
    };

    public static string CommStatus(int status) => status switch
    {
        0 => "Unknown",
        1 => "Communication failed",
        2 => "Communication OK",
        _ => $"Status {status}",
    };

    public static string CommError(int errorCode) => errorCode switch
    {
        0 => "No error",
        1 => "Timeout",
        2 => "Reply too long",
        3 => "Command too long",
        4 => "CRC error",
        5 => "Sequence number",
        6 => "Detached",
        7 => "Deleted",
        8 => "Cipher",
        20 => "Log on",
        21 => "No error (AES)",
        30 => "SCP type",
        _ => $"Error {errorCode}",
    };

    public static string CommandStatus(int status) => status switch
    {
        0 => "FAILED",
        1 => "OK",
        2 => "NAK",
        3 => "BAD COMMAND",
        _ => $"Status {status}",
    };

    public static string NakReason(int reason) => reason switch
    {
        0 => "Invalid packet header",
        4 => "Command content error",
        5 => "Requires password logon",
        6 => "Port in standby mode",
        7 => "Failed logon (password / encryption key)",
        8 => "Controller in degraded mode",
        _ => "Invalid command type",
    };

    /// <summary>The wrapper's name for a reply type (<c>enSCPReplyCmndStatus</c> …); null when the wrapper has none.</summary>
    public static string? ReplyTypeName(int replyType) => WrapperName(typeof(HID.Aero.ScpdNet.Wrapper.enSCPReplyType), replyType);

    /// <summary>The wrapper's name for a transaction type (<c>tranTypeCoSDoor</c> …); null when the wrapper has none.</summary>
    public static string? TransactionTypeName(int transactionType) => WrapperName(typeof(HID.Aero.ScpdNet.Wrapper.tranType), transactionType);

    /// <summary><see cref="Enum.ToObject(Type, long)"/> first, so the lookup works whatever the enum's underlying type.</summary>
    private static string? WrapperName(Type enumType, int value) => Enum.GetName(enumType, Enum.ToObject(enumType, value));
}
