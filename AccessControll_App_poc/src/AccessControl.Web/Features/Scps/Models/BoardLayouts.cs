using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Web.Features.Scps.Models;

/// <summary>What a terminal group is wired to in the configuration.</summary>
public enum PinGroupKind
{
    Reader = 1,
    Input = 2,
    Relay = 3,
    DedicatedInput = 4,
    Power = 5,
    IoModule = 6,
    NotUsed = 7,
}

/// <summary>
/// One terminal block group as printed on the board. <see cref="Index"/> is the reader terminal (0 = READER 1), the
/// input number, the relay number (zero-based, as in commands 110 / 111) or the RS-485 port for IO module groups.
/// </summary>
public sealed record PinGroup(string Name, IReadOnlyList<string> Pins, PinGroupKind Kind, int Index = -1, DedicatedInput Dedicated = DedicatedInput.None);

/// <summary>
/// The physical top view of an HID Aero board: terminal groups per edge (top to bottom, left to right), the status
/// LED labels and the printed details. Transcribed from HID's board drawing in the Aero Getting Started guide
/// (<c>aero x1100 all.jpg</c>, X1100 / X100 / X200 / X300) and the installation guides PLT-04233 … 04236.
/// </summary>
public sealed record BoardLayout(
    SioModel Model,
    string Printed,
    IReadOnlyList<PinGroup> Top,
    IReadOnlyList<PinGroup> Left,
    IReadOnlyList<PinGroup> Right,
    IReadOnlyList<PinGroup> Bottom,
    string BottomTitle,
    IReadOnlyList<string> LedsLeft,
    IReadOnlyList<string> LedsRight,
    bool HasRelayModules,
    bool DipTopLeft,
    int DipSwitches);

public static class BoardLayouts
{
    private static readonly string[] ReaderPins =
        ["READER POWER", "GROUND", "D0 / DAT / B", "D1 / CLK / A", "GROUND", "GREEN LED", "RED LED", "BEEPER", "NO CONNECTION", "GROUND"];

    private static readonly string[] InputPins = ["+", "−"];
    private static readonly string[] RelayPins = ["NO", "C", "NC"];

    /// <summary>TAMPER, AC FAIL, BATT FAIL (+ −) and 12-24 VDC (− +) along the top of every board.</summary>
    private static readonly PinGroup[] TopPower =
    [
        new("TAMPER", InputPins, PinGroupKind.DedicatedInput, Dedicated: DedicatedInput.Tamper),
        new("AC FAIL", InputPins, PinGroupKind.DedicatedInput, Dedicated: DedicatedInput.AcFail),
        new("BATT FAIL", InputPins, PinGroupKind.DedicatedInput, Dedicated: DedicatedInput.BatteryFail),
        new("12-24 VDC", ["−", "+"], PinGroupKind.Power),
    ];

    /// <summary>External boards: IO MODULE IN (A B GND), OUT (A B GND) and 12-24 VDC along the bottom.</summary>
    private static readonly PinGroup[] ExternalBottom =
    [
        new("IN", ["A", "B", "GND"], PinGroupKind.IoModule),
        new("OUT", ["A", "B", "GND"], PinGroupKind.IoModule),
        new("12-24 VDC", ["−", "+"], PinGroupKind.Power),
    ];

    private static PinGroup Reader(int terminal) => new($"READER {terminal + 1}", ReaderPins, PinGroupKind.Reader, terminal);

    private static PinGroup Input(int number) => new($"IN {number + 1}", InputPins, PinGroupKind.Input, number);

    private static PinGroup Relay(int number) => new($"RELAY {number + 1}", RelayPins, PinGroupKind.Relay, number);

    private static readonly Dictionary<SioModel, BoardLayout> Layouts = new()
    {
        [SioModel.X1100Internal] = new(
            SioModel.X1100Internal,
            "AERO X1100",
            TopPower,
            [Reader(0), Input(0), Input(1), Relay(0), Relay(1)],
            [Reader(1), Input(2), Input(3), Relay(2), Relay(3)],
            [new("PORT 1", ["A", "B", "GND"], PinGroupKind.IoModule, 1), new("PORT 2", ["A", "B", "GND"], PinGroupKind.IoModule, 2)],
            "IO MODULE",
            ["ONLINE", "HOST COMM", "IO INTERNAL", "BATT FAIL", "AC FAIL", "TAMPER", "IN 1", "IN 2", "IN 3", "IN 4", "ETHERNET",
             "IO MODULE PORT 1", "IO MODULE PORT 2", "READER 1", "READER 2"],
            [],
            HasRelayModules: true,
            DipTopLeft: true,
            DipSwitches: 4),

        [SioModel.X100] = new(
            SioModel.X100,
            "AERO X100",
            TopPower,
            [Reader(0), Input(0), Input(1), Relay(0), Relay(1)],
            [Reader(1), Input(2), Input(3), Relay(2), Relay(3)],
            ExternalBottom,
            "IO MODULE",
            ["ONLINE", "COMM", "BATT FAIL", "AC FAIL", "TAMPER", "IN 1", "IN 2", "IN 3", "IN 4", "READER 1", "READER 2"],
            [],
            HasRelayModules: true,
            DipTopLeft: false,
            DipSwitches: 8),

        // Version B has the same terminals and LEDs as the X100 (install guide PLT-08111).
        [SioModel.X100B] = new(
            SioModel.X100B,
            "AERO X100B",
            TopPower,
            [Reader(0), Input(0), Input(1), Relay(0), Relay(1)],
            [Reader(1), Input(2), Input(3), Relay(2), Relay(3)],
            ExternalBottom,
            "IO MODULE",
            ["ONLINE", "COMM", "BATT FAIL", "AC FAIL", "TAMPER", "IN 1", "IN 2", "IN 3", "IN 4", "READER 1", "READER 2"],
            [],
            HasRelayModules: true,
            DipTopLeft: false,
            DipSwitches: 8),

        [SioModel.X200] = new(
            SioModel.X200,
            "AERO X200",
            TopPower,
            [.. Enumerable.Range(0, 8).Select(Input), new PinGroup("NOT USED", ["NOT USED"], PinGroupKind.NotUsed), Relay(0)],
            [.. Enumerable.Range(8, 8).Select(Input), new PinGroup("NOT USED", ["NOT USED"], PinGroupKind.NotUsed), Relay(1)],
            ExternalBottom,
            "IO MODULE",
            ["ONLINE", "COMM", "BATT FAIL", "AC FAIL", "TAMPER", "IN 1", "IN 2", "IN 3", "IN 4", "IN 5", "IN 6", "IN 7", "IN 8"],
            ["IN 9", "IN 10", "IN 11", "IN 12", "IN 13", "IN 14", "IN 15", "IN 16"],
            HasRelayModules: false,
            DipTopLeft: false,
            DipSwitches: 8),

        [SioModel.X300] = new(
            SioModel.X300,
            "AERO X300",
            TopPower,
            [.. Enumerable.Range(0, 6).Select(Relay), Input(0)],
            [.. Enumerable.Range(6, 6).Select(Relay), Input(1)],
            ExternalBottom,
            "IO MODULE",
            ["ONLINE", "COMM", "BATT FAIL", "AC FAIL", "TAMPER", "IN 1", "IN 2"],
            [],
            HasRelayModules: false,
            DipTopLeft: false,
            DipSwitches: 8),
    };

    public static BoardLayout For(SioModel model) => Layouts[model];
}
