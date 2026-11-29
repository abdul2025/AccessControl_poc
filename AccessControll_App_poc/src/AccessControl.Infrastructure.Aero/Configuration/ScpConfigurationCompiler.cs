using System.Security.Cryptography;
using System.Text;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Enums.Scps;
using AccessControl.Infrastructure.Aero.Commands;
using HID.Aero.ScpdNet.Wrapper;
using static AccessControl.Infrastructure.Aero.Configuration.HardwareConfigurationCommands;

namespace AccessControl.Infrastructure.Aero.Configuration;

/// <summary>
/// One SDK command of the full sequence: its phase, the structure to post and its HID string form.
/// <see cref="Payload"/> is null for a command whose values are still open (shown with "…" in <see cref="Text"/>).
/// </summary>
public sealed record CompiledCommand(ScpCommandPhase Phase, AeroCommand Command, string Target, IConfigCommand? Payload, string Text);

/// <summary>
/// The full command sequence for one published version. Only the <see cref="ScpCommandPhase.Configuration"/> commands
/// belong to the version: <see cref="CommandHash"/> (SHA-256 of their text lines) covers them alone and goes into the
/// controller's config marker together with the version number (docs/plans/configuration-lifecycle-explained.md).
/// </summary>
public sealed record CompiledConfiguration(IReadOnlyList<CompiledCommand> Commands, string CommandHash)
{
    public IEnumerable<CompiledCommand> Configuration => Commands.Where(command => command.Phase == ScpCommandPhase.Configuration);
}

/// <summary>
/// Turns a published <see cref="ScpConfigurationSnapshot"/> into the full sequence the Gateway runs on a connection:
/// <list type="number">
/// <item>Connection — 1107 → 1105 → 1116 → 302 (every connection; the controller's stored allocation).</item>
/// <item>Check — 1853, 1851 (is a download needed?).</item>
/// <item>Configuration — 108 per port → 109 disabled → 110 → 111 → 112 → 113 → 114 → 115 → 109 enabled
/// (SDK §5.15; docs/plans/step-4-sdk-commands.md §5.3). Sent only when the controller is out of date.</item>
/// <item>Finish — 1852 → 211 (4, 5) after a successful download; 303 always.</item>
/// </list>
/// Pure code: no driver, no database — the same snapshot always gives the same commands and hash.
/// </summary>
public static class ScpConfigurationCompiler
{
    private const string OpenD2 = "values to be confirmed (open item D2)";
    private const string OpenD3 = "values to be confirmed (open item D3)";

    private const short DefaultDebounce = 4;     // guide ch. 04
    private const short ExitButtonDebounce = 2;  // HID recommendation for REX buttons

    // OSDP reader (command 112) — HID sample 04_four_osdp_readers: dt_fmt 1, LED mode 7 (IDRDR_L_OSDP).
    private const short WiegandDataFormat = 1;   // IDRDR_D1D0; HID also sets it for OSDP readers
    private const short OsdpLedDriveMode = 7;
    private const short WiegandLedDriveMode = 1; // IDRDR_L_BICOLOR
    private const short WiegandKeypadMode = 2;   // 4-bit keypad
    private const int OsdpAddressShift = 32;     // osdp_flags bits 5-6
    private const int OsdpSecureChannelFlag = 128;  // osdp_flags bit 7

    public static CompiledConfiguration Compile(ScpConfigurationSnapshot snapshot)
    {
        var scp = snapshot.ScpNumber;
        var commands = new List<CompiledCommand>();
        var phase = ScpCommandPhase.Connection;

        void Add(AeroCommand command, string target, IConfigCommand payload) =>
            commands.Add(new CompiledCommand(phase, command, target, payload, AeroCommandText.Format(command, payload)));

        // A command whose field values are not confirmed yet: listed for the full picture, never sent from this row.
        void AddOpen(AeroCommand command, string arguments, string target) =>
            commands.Add(new CompiledCommand(phase, command, target, Payload: null, $"{(short)command} {scp} {arguments}"));

        // ── Connection: accepts the controller; 1107 must arrive within ~15 s and 1105 right after it. ──
        var allocation = snapshot.Allocation;
        Add(AeroCommand.ScpDeviceSpecification,
            $"Accept the connection: memory layout — {allocation.Transactions:N0} events, GMT offset {allocation.GmtOffsetSeconds} s",
            ControllerSessionCommands.DeviceSpecification(scp, allocation.Transactions, allocation.GmtOffsetSeconds));
        Add(AeroCommand.AccessDatabaseSpecification,
            $"Card database layout — {allocation.Cards:N0} cards, {allocation.AccessLevelsPerCard} access levels per card",
            ControllerSessionCommands.AccessDatabaseSpecification(scp, allocation.Cards, allocation.AccessLevelsPerCard));
        Add(AeroCommand.DaylightSavingTimeConfiguration, "Daylight saving: none (one entry in the past)",
            ControllerSessionCommands.NoDaylightSaving(scp));
        Add(AeroCommand.TimeSet, "Set the controller clock to the host's UTC time at sending", ControllerSessionCommands.TimeSet(scp));

        // ── Check: what does the controller already hold? ──
        phase = ScpCommandPhase.Check;
        AddOpen(AeroCommand.StructureStatusRequest, "…",
            $"Read the memory allocations — differ from 1107 / 1105 → Failed: re-initialize required; {OpenD2}");
        AddOpen(AeroCommand.MemoryRead, "…",
            $"Read the config marker (version + command hash) — equal to this version → nothing below is sent; {OpenD2}");

        // ── Configuration: this version's download. ──
        phase = ScpCommandPhase.Configuration;
        var sios = snapshot.Sios.OrderBy(sio => sio.Number).ToList();
        var doors = snapshot.Doors.OrderBy(door => door.Number).ToList();

        // 108 — one SIO communication driver per port in use.
        foreach (var port in sios.Select(sio => sio.Port).Distinct().Order())
        {
            var (msp1Number, portNumber, label) = PortOf(port);
            Add(AeroCommand.SioDriver, $"SIO driver {msp1Number}: {label}",
                SioDriver(scp, msp1Number, portNumber, port == SioPort.Internal));
        }

        // 109 — boards disabled while their points are configured.
        foreach (var sio in sios)
        {
            Add(AeroCommand.Sio, $"{Describe(sio)} — disabled while configuring", SioCommand(scp, sio, enable: false));
        }

        // 110 — inputs. Exit buttons get the shorter debounce.
        var exitButtons = doors.Select(door => door.ExitButton).OfType<SnapshotPointRef>().ToHashSet();
        foreach (var sio in sios)
        {
            foreach (var input in sio.Inputs.OrderBy(input => input.Number))
            {
                var isExitButton = exitButtons.Contains(new SnapshotPointRef(sio.Number, input.Number));
                Add(AeroCommand.Input,
                    $"SIO {sio.Number} input {input.Number} '{input.Name}' — {ContactText(input)}{(isExitButton ? ", exit button" : string.Empty)}",
                    Input(scp, sio.Number, input.Number, CircuitType(input), isExitButton ? ExitButtonDebounce : DefaultDebounce));
            }
        }

        // 111 — relays.
        foreach (var sio in sios)
        {
            foreach (var output in sio.Outputs.OrderBy(output => output.Number))
            {
                Add(AeroCommand.Output, $"SIO {sio.Number} relay {output.Number} '{output.Name}'", Output(scp, sio.Number, output.Number));
            }
        }

        // 112 — readers.
        foreach (var reader in snapshot.Readers.OrderBy(reader => reader.Sio).ThenBy(reader => reader.Number))
        {
            Add(AeroCommand.Reader, $"SIO {reader.Sio} reader {reader.Number} '{reader.Name}' — {ReaderText(reader)}", ReaderCommand(scp, reader));
        }

        // 113 / 114 — numbered by position among all inputs / relays of the controller (step-4-sdk-commands.md §6.3).
        var inputOffsets = Offsets(sios, model => model.Inputs);
        var outputOffsets = Offsets(sios, model => model.Outputs);

        foreach (var sio in sios)
        {
            foreach (var input in sio.Inputs.Where(input => input.Monitored).OrderBy(input => input.Number))
            {
                var monitorPoint = (short)(inputOffsets[sio.Number] + input.Number);
                Add(AeroCommand.MonitorPoint, $"Monitor point {monitorPoint}: SIO {sio.Number} input {input.Number} '{input.Name}'",
                    MonitorPoint(scp, monitorPoint, sio.Number, input.Number));
            }
        }

        // Relays that lock a door are driven by the door's ACR, never as control points.
        var doorLocks = doors.Select(door => door.Lock).ToHashSet();
        foreach (var sio in sios)
        {
            foreach (var output in sio.Outputs.Where(output => !doorLocks.Contains(new SnapshotPointRef(sio.Number, output.Number))).OrderBy(output => output.Number))
            {
                var controlPoint = (short)(outputOffsets[sio.Number] + output.Number);
                Add(AeroCommand.ControlPoint, $"Control point {controlPoint}: SIO {sio.Number} relay {output.Number} '{output.Name}', pulse {output.PulseSeconds} s",
                    ControlPoint(scp, controlPoint, sio.Number, output.Number, output.PulseSeconds));
            }
        }

        // 115 — doors; a door with an exit reader adds its paired exit ACR right after the entry ACR.
        foreach (var door in doors)
        {
            var heldOpen = $"held open {door.HeldOpenSeconds} s = {AccessControlReaderCommand.HeldOpenUnits(door.HeldOpenSeconds)} × 2 s";
            if (door.ExitAcrNumber is { } exitAcr && door.ExitReader is { } exitReader)
            {
                Add(AeroCommand.AccessControlReader,
                    $"Door {door.Number} '{door.Name}' — entry ACR {door.Number}, paired with exit ACR {exitAcr}; {door.AccessMode}, {heldOpen}",
                    AccessControlReaderCommand.Entry(scp, door));
                Add(AeroCommand.AccessControlReader,
                    $"Door {door.Number} '{door.Name}' — exit ACR {exitAcr} (reads only; entry ACR {door.Number} opens the door)",
                    AccessControlReaderCommand.Exit(scp, door, exitAcr, exitReader));
            }
            else
            {
                Add(AeroCommand.AccessControlReader,
                    $"Door {door.Number} '{door.Name}' — ACR {door.Number}; {door.AccessMode}, {heldOpen}",
                    AccessControlReaderCommand.Entry(scp, door));
            }
        }

        // 109 — boards enabled again, now fully configured.
        foreach (var sio in sios)
        {
            Add(AeroCommand.Sio, $"{Describe(sio)} — enabled", SioCommand(scp, sio, enable: true));
        }

        // The hash covers the configuration only, so it is computed before the finish phase (1852 carries it).
        var commandHash = Hash(commands.Where(command => command.Phase == ScpCommandPhase.Configuration));

        // ── Finish: only after every configuration command came back OK; 303 in every outcome. ──
        phase = ScpCommandPhase.Finish;
        AddOpen(AeroCommand.RemoteMemoryWrite, $"… v{snapshot.Version} {commandHash[..12]}…",
            $"Write the config marker: version {snapshot.Version} + command hash — last, so a failed run keeps the old marker; {OpenD2}");
        AddOpen(AeroCommand.DualPortControl, "… 4", $"Save the configuration to flash; {OpenD3}");
        AddOpen(AeroCommand.DualPortControl, "… 5", $"Save the card database to flash; {OpenD3}");
        Add(AeroCommand.SetTransactionLogIndex, "Turn on event reporting from the last reported event (sent in every outcome)",
            ControllerSessionCommands.EnableTransactionReporting(scp));

        return new CompiledConfiguration(commands, commandHash);

        CC_SIO SioCommand(short scpNumber, SnapshotSio sio, bool enable) =>
            Sio(scpNumber, sio.Number, HardwareCatalog.For(sio.Model), PortOf(sio.Port).Msp1Number, sio.Address, enable);

        string Describe(SnapshotSio sio) =>
            $"SIO {sio.Number} '{sio.Name}' ({HardwareCatalog.For(sio.Model).DisplayName}, {PortOf(sio.Port).Label}, address {sio.Address})";
    }

    /// <summary>
    /// Fixed driver numbers per port so they never change between versions: internal = 0 (port 3),
    /// RS-485 port 1 = 1, RS-485 port 2 = 2 (1107 allocates 3 drivers).
    /// </summary>
    private static (short Msp1Number, short PortNumber, string Label) PortOf(SioPort port) => port switch
    {
        SioPort.Internal => (0, 3, "internal port"),
        SioPort.Rs485Port1 => (1, 1, "RS-485 port 1"),
        SioPort.Rs485Port2 => (2, 2, "RS-485 port 2"),
        _ => throw new InvalidOperationException($"Unknown SIO port {port}."),
    };

    /// <summary>Command 110 <c>icvt_num</c> (SDK §6.5; step-4-sdk-commands.md §6.1).</summary>
    private static short CircuitType(SnapshotInput input) => (input.Contact, input.Supervised) switch
    {
        (InputContact.NormallyClosed, false) => 0,
        (InputContact.NormallyOpen, false) => 1,
        (InputContact.NormallyClosed, true) => 2,
        (InputContact.NormallyOpen, true) => 3,
        _ => throw new InvalidOperationException($"Unknown input contact {input.Contact}."),
    };

    private static string ContactText(SnapshotInput input) =>
        (input.Contact == InputContact.NormallyClosed ? "normally closed" : "normally open")
        + (input.Supervised ? ", supervised" : string.Empty);

    private static CC_RDR ReaderCommand(short scp, SnapshotReader reader) => reader.Interface switch
    {
        ReaderInterface.Osdp => Reader(scp, reader.Sio, reader.Number, WiegandDataFormat, keypadMode: 0, OsdpLedDriveMode, OsdpFlags(reader)),
        ReaderInterface.Wiegand => Reader(scp, reader.Sio, reader.Number, WiegandDataFormat,
            reader.HasKeypad ? WiegandKeypadMode : (short)0, WiegandLedDriveMode, osdpFlags: 0),
        _ => throw new InvalidOperationException($"Unknown reader interface {reader.Interface}."),
    };

    /// <summary><c>osdp_flags</c> = baud code + address × 32 + 128 for Secure Channel (step-4-sdk-commands.md §6.2).</summary>
    private static short OsdpFlags(SnapshotReader reader) =>
        (short)((int)reader.OsdpBaudRate + (reader.OsdpAddress * OsdpAddressShift) + (reader.SecureChannel ? OsdpSecureChannelFlag : 0));

    private static string ReaderText(SnapshotReader reader) => reader.Interface == ReaderInterface.Osdp
        ? $"OSDP address {reader.OsdpAddress}, {reader.OsdpBaudRate}{(reader.SecureChannel ? ", secure channel" : string.Empty)}"
        : $"Wiegand{(reader.HasKeypad ? " with keypad" : string.Empty)}";

    private static Dictionary<short, int> Offsets(IEnumerable<SnapshotSio> sios, Func<SioModelSpec, int> count)
    {
        var offsets = new Dictionary<short, int>();
        var next = 0;
        foreach (var sio in sios)
        {
            offsets[sio.Number] = next;
            next += count(HardwareCatalog.For(sio.Model));
        }

        return offsets;
    }

    private static string Hash(IEnumerable<CompiledCommand> commands) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', commands.Select(command => command.Text)))));
}
