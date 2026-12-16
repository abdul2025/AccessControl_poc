using System.Globalization;
using AccessControl.Application.Features.Scps;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Enums.ControllerActivity;

namespace AccessControl.Application.Features.ControllerActivity;

/// <summary>
/// Readable source and meaning of a stored transaction. Source type values are the wrapper's <c>tranSrc</c> enum
/// (HIDAeroWrap64 4.7.1.32 from SDK package 4.7.1.41, read from the assembly 2026-12-07); the Web cannot reference the wrapper, so they are copied
/// here. Source numbers are read back through the controller's published configuration
/// (<see cref="ScpPointNumbering"/> for inputs and relays, door / exit ACR numbers for access points).
/// </summary>
public static class TransactionSources
{
    public const short ScpDiagnostics = 0;
    public const short ScpCommunication = 1;
    public const short ScpLocal = 2;
    public const short SioDiagnostics = 3;
    public const short SioCommunication = 4;
    public const short SioTamper = 5;
    public const short SioPower = 6;
    public const short MonitorPoint = 7;
    public const short ControlPoint = 8;
    public const short Acr = 9;
    public const short AcrTamper = 10;
    public const short AcrDoor = 11;
    public const short AcrRex0 = 13;
    public const short AcrRex1 = 14;
    public const short TimeZone = 15;
    public const short Procedure = 16;
    public const short Trigger = 17;
    public const short TriggerVariable = 18;
    public const short MonitorPointGroup = 19;
    public const short Area = 20;
    public const short AcrTamperAlternate = 21;
    public const short SioEmergency = 23;
    public const short LoginService = 24;

    /// <summary>Transaction type 7 (TypeCoS, SDK §11.10).</summary>
    public const short ChangeOfStateType = 7;

    private static readonly Dictionary<TransactionSourceGroup, short[]> Groups = new()
    {
        [TransactionSourceGroup.Controller] = [ScpDiagnostics, ScpCommunication, ScpLocal, LoginService],
        [TransactionSourceGroup.Boards] = [SioDiagnostics, SioCommunication, SioTamper, SioPower, SioEmergency],
        [TransactionSourceGroup.Inputs] = [MonitorPoint],
        [TransactionSourceGroup.Relays] = [ControlPoint],
        [TransactionSourceGroup.AccessPoints] = [Acr, AcrTamper, AcrDoor, AcrRex0, AcrRex1, AcrTamperAlternate],
    };

    /// <summary>Every source type of the named groups; <see cref="TransactionSourceGroup.Other"/> is "none of these".</summary>
    public static IReadOnlyList<short> GroupedTypes { get; } = Groups.Values.SelectMany(types => types).ToArray();

    /// <summary>The source types of <paramref name="group"/>; empty for <see cref="TransactionSourceGroup.Other"/>.</summary>
    public static IReadOnlyList<short> TypesOf(TransactionSourceGroup group) => Groups.TryGetValue(group, out var types) ? types : [];

    public static string TypeName(short sourceType) => sourceType switch
    {
        ScpDiagnostics => "Controller diagnostics",
        ScpCommunication => "Host communication",
        ScpLocal => "Controller",
        SioDiagnostics => "Board diagnostics",
        SioCommunication => "Board communication",
        SioTamper => "Board cabinet tamper",
        SioPower => "Board power",
        MonitorPoint => "Input",
        ControlPoint => "Relay",
        Acr => "Access point",
        AcrTamper => "Reader tamper",
        AcrDoor => "Door",
        AcrRex0 => "Exit button",
        AcrRex1 => "Exit button 2",
        TimeZone => "Time zone",
        Procedure => "Procedure",
        Trigger => "Trigger",
        TriggerVariable => "Trigger variable",
        MonitorPointGroup => "Monitor point group",
        Area => "Area",
        AcrTamperAlternate => "Reader tamper (alternate reader)",
        SioEmergency => "Board emergency",
        LoginService => "Login service",
        _ => string.Create(CultureInfo.InvariantCulture, $"Source type {sourceType}"),
    };

    /// <summary>The source number is an ACR number.</summary>
    public static bool IsAccessPoint(short sourceType) =>
        sourceType is Acr or AcrTamper or AcrDoor or AcrRex0 or AcrRex1 or AcrTamperAlternate;

    /// <summary>
    /// "Input 12 · 'IN 5' — SIO 1 'SIO 1', input 4". Falls back to the source type and number when there is no published
    /// configuration or the number is not in it.
    /// </summary>
    public static string Describe(short sourceType, short sourceNumber, ScpConfigurationSnapshot? snapshot)
    {
        var name = TypeName(sourceType);
        var plain = sourceType is ScpDiagnostics or ScpCommunication or ScpLocal
            ? name
            : string.Create(CultureInfo.InvariantCulture, $"{name} {sourceNumber}");
        if (snapshot is null)
        {
            return plain;
        }

        switch (sourceType)
        {
            case MonitorPoint when ScpPointNumbering.Input(snapshot, sourceNumber) is { } input:
                return string.Create(CultureInfo.InvariantCulture,
                    $"{plain} · '{input.Input?.Name ?? "?"}' — SIO {input.Sio.Number} '{input.Sio.Name}', input {input.Number}");

            case ControlPoint when ScpPointNumbering.Output(snapshot, sourceNumber) is { } output:
                return string.Create(CultureInfo.InvariantCulture,
                    $"{plain} · '{output.Output?.Name ?? "?"}' — SIO {output.Sio.Number} '{output.Sio.Name}', relay {output.Number}");

            case var _ when IsAccessPoint(sourceType):
                var entry = snapshot.Doors.FirstOrDefault(door => door.Number == sourceNumber);
                var exit = snapshot.Doors.FirstOrDefault(door => door.ExitAcrNumber == sourceNumber);
                return entry is not null
                    ? string.Create(CultureInfo.InvariantCulture, $"{name} · '{entry.Name}' (ACR {sourceNumber}, entry)")
                    : exit is not null
                        ? string.Create(CultureInfo.InvariantCulture, $"{name} · '{exit.Name}' (ACR {sourceNumber}, exit)")
                        : plain;

            case SioDiagnostics or SioCommunication or SioTamper or SioPower or SioEmergency:
                var sio = snapshot.Sios.FirstOrDefault(sio => sio.Number == sourceNumber);
                return sio is null ? plain : string.Create(CultureInfo.InvariantCulture, $"{name} · SIO {sio.Number} '{sio.Name}'");

            default:
                return plain;
        }
    }

    /// <summary>
    /// Meaning of a change-of-state code (type 7), from the code table in HID's Aero Getting Started Guide v1.2
    /// (GetTypeCoSTranCodeDescription); codes 3 / 4 read differently for a relay. Null for other types and for reader
    /// tamper, whose status the guide decodes separately.
    /// </summary>
    public static string? Meaning(short transactionType, short transactionCode, short sourceType)
    {
        if (transactionType != ChangeOfStateType || sourceType is AcrTamper or AcrTamperAlternate)
        {
            return null;
        }

        var relay = sourceType == ControlPoint;
        return transactionCode switch
        {
            1 => "Disconnected",
            2 => "Unknown (offline, no report)",
            3 => relay ? "Relay off" : "Secure",
            4 => relay ? "Relay on" : "Alarm",
            5 => "Fault",
            6 => "Exit delay",
            7 => "Entry delay",
            _ => null,
        };
    }
}
