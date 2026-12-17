using System.Security.Cryptography;
using System.Text;
using AccessControl.Application.Features.Scps;
using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Enums.Scps;
using AccessControl.Infrastructure.Aero.Commands;
using AccessControl.Infrastructure.Aero.Provisioning;
using HID.Aero.ScpdNet.Wrapper;
using static AccessControl.Infrastructure.Aero.Configuration.HardwareConfigurationCommands;

namespace AccessControl.Infrastructure.Aero.Configuration;

/// <summary>
/// One SDK command of the full sequence: its phase, the structure to post and its HID string form.
/// <see cref="Payload"/> is null for a command the wrapper has no structure for (1852): it is posted as <see cref="Text"/>.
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
/// <item>Configuration — 108 per port → 109 disabled (removed boards stay disabled) → 110 → 111 → 112 → 113 → 114 → 115
/// → 109 enabled → 308 per ACR → 1102 card formats (SDK §5.15, §8.8; spec §6.1; docs/plans/step-4-sdk-commands.md §5.3).
/// Objects that earlier versions defined and this one does not are cleared in the same pass (112 OSDP clear, 113 / 114 /
/// 115 with SIO −1, 308 mode 1, 1102 function_id 0).
/// Sent only when the controller is out of date.</item>
/// <item>Finish — 1852 allocate + write marker → 211 (4, 5) after a successful download; 303 always.</item>
/// </list>
/// Pure code: no driver, no database — the same snapshot always gives the same commands and hash.
/// </summary>
public static class ScpConfigurationCompiler
{
    private const short DefaultDebounce = 4;     // guide ch. 04
    private const short ExitButtonDebounce = 2;  // HID recommendation for REX buttons

    // OSDP reader (command 112) — HID sample 04_four_osdp_readers: dt_fmt 1, LED mode 7 (IDRDR_L_OSDP).
    private const short WiegandDataFormat = 1;   // IDRDR_D1D0; HID also sets it for OSDP readers
    private const short OsdpLedDriveMode = 7;
    private const short WiegandLedDriveMode = 1; // IDRDR_L_BICOLOR
    private const short WiegandKeypadMode = 2;   // 4-bit keypad
    private const int OsdpAddressShift = 32;     // osdp_flags bits 5-6
    private const int OsdpSecureChannelFlag = 128;  // osdp_flags bit 7
    private const int OsdpNoDiscoverFlag = 8;       // osdp_flags bit 3

    /// <param name="snapshot">The version to compile.</param>
    /// <param name="earlierVersions">
    /// Every earlier published version of the same controller. Objects they defined that this version no longer has are
    /// cleared on the controller (spec §3.7 rule 3a). Immutable inputs, so the result stays deterministic.
    /// </param>
    public static CompiledConfiguration Compile(ScpConfigurationSnapshot snapshot, IReadOnlyList<ScpConfigurationSnapshot> earlierVersions)
    {
        var scp = snapshot.ScpNumber;
        var commands = new List<CompiledCommand>();
        var phase = ScpCommandPhase.Connection;

        void Add(AeroCommand command, string target, IConfigCommand payload) =>
            commands.Add(new CompiledCommand(phase, command, target, payload, AeroCommandText.Format(command, payload)));

        // A command the wrapper has no structure for (1852): posted in its HID string form.
        void AddText(AeroCommand command, string target, string text) =>
            commands.Add(new CompiledCommand(phase, command, target, Payload: null, text));

        // ── Connection: accepts the controller; 1107 must arrive within ~15 s and 1105 right after it. ──
        var allocation = snapshot.Allocation;
        Add(AeroCommand.ScpDeviceSpecification,
            $"Accept the connection: memory layout — {allocation.Transactions:N0} events, GMT offset {allocation.GmtOffsetSeconds} s",
            ControllerSessionCommands.DeviceSpecification(scp, allocation.Transactions, allocation.GmtOffsetSeconds));
        Add(AeroCommand.AccessDatabaseSpecification,
            $"Card database layout — {allocation.Cards:N0} cards, {allocation.AccessLevelsPerCard} access levels per card, PINs up to {allocation.EffectivePinDigits} digits",
            ControllerSessionCommands.AccessDatabaseSpecification(scp, allocation.Cards, allocation.AccessLevelsPerCard, allocation.EffectivePinDigits));
        Add(AeroCommand.DaylightSavingTimeConfiguration, "Daylight saving: none (one entry in the past)",
            ControllerSessionCommands.NoDaylightSaving(scp));
        Add(AeroCommand.TimeSet, "Set the controller clock to the host's UTC time at sending", ControllerSessionCommands.TimeSet(scp));

        // ── Check: what does the controller already hold? ──
        phase = ScpCommandPhase.Check;
        Add(AeroCommand.StructureStatusRequest,
            "Read the SIO, monitor point, control point and ACR allocations — fewer than 1107 allocates → Failed: re-initialize required",
            ProvisioningCommands.StructureStatusRequest(scp));
        Add(AeroCommand.MemoryRead,
            "Read the config marker (version + command hash) — equal to this version → nothing below is sent",
            ProvisioningCommands.MarkerRead(scp));

        // ── Configuration: this version's download. ──
        phase = ScpCommandPhase.Configuration;
        var sios = snapshot.Sios.OrderBy(sio => sio.Number).ToList();
        var doors = snapshot.Doors.OrderBy(door => door.Number).ToList();
        var current = Footprint.Of(snapshot);
        var scanOrders = ScanOrders(sios, doors);

        // What earlier versions put on the controller and this one no longer has. The controller keeps every object it
        // was given until it is overwritten, so these are cleared explicitly. All earlier versions count, because the
        // controller may still hold any of them (it may have missed the versions in between).
        var earlier = earlierVersions.Select(Footprint.Of).ToList();
        var removedSios = earlier.SelectMany(footprint => footprint.Sios.Values)
            .Where(sio => !current.Sios.ContainsKey(sio.Number))
            .DistinctBy(sio => sio.Number).OrderBy(sio => sio.Number).ToList();
        var staleOsdpReaders = earlier.SelectMany(footprint => footprint.OsdpReaders)
            .Where(slot => current.Sios.ContainsKey(slot.Sio) && !current.OsdpReaders.Contains(slot))
            .Distinct().OrderBy(slot => slot.Sio).ThenBy(slot => slot.Number).ToList();
        var staleMonitorPoints = Stale(earlier.SelectMany(footprint => footprint.MonitorPoints), current.MonitorPoints);
        var staleControlPoints = Stale(earlier.SelectMany(footprint => footprint.ControlPoints), current.ControlPoints);
        var staleAcrs = Stale(earlier.SelectMany(footprint => footprint.Acrs), current.Acrs);
        var staleCardFormats = Stale(earlier.SelectMany(footprint => footprint.CardFormats), current.CardFormats);
        var cardFormats = snapshot.EffectiveCardFormats.OrderBy(format => format.Number).ToList();
        var cardFormatMask = CardFormatCommands.Mask(cardFormats);
        var cardFormatText = cardFormats.Count == 0
            ? "no card formats (raw reads, 3:1)"
            : $"card formats {string.Join(", ", cardFormats.Select(format => format.Number))} (cd_format {cardFormatMask})";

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
            Add(AeroCommand.Sio, $"{Describe(sio)}{ScanOrderText(sio)} — disabled while configuring", SioCommand(scp, sio, enable: false));
        }

        // 109 — boards removed since an earlier version: disabled for good, so the controller stops polling them.
        foreach (var sio in removedSios)
        {
            Add(AeroCommand.Sio, $"{Describe(sio)} — removed: disabled", SioCommand(scp, sio, enable: false, InputScanOrder.Normal));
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

        // 112 — reader slots that had an OSDP reader in an earlier version and have none now: OSDP cleared first.
        foreach (var slot in staleOsdpReaders)
        {
            Add(AeroCommand.Reader, $"SIO {slot.Sio} reader {slot.Number} — no OSDP reader any more: OSDP configuration cleared",
                ClearOsdpReader(scp, slot.Sio, slot.Number));
        }

        // 112 — readers.
        foreach (var reader in snapshot.Readers.OrderBy(reader => reader.Sio).ThenBy(reader => reader.Number))
        {
            Add(AeroCommand.Reader, $"SIO {reader.Sio} reader {reader.Number} '{reader.Name}' — {ReaderText(reader)}", ReaderCommand(scp, reader));
        }

        // 113 — monitor points no longer used are unlinked first (SIO −1), then the current ones.
        foreach (var monitorPoint in staleMonitorPoints)
        {
            Add(AeroCommand.MonitorPoint, $"Monitor point {monitorPoint}: no longer used — unlinked", ClearMonitorPoint(scp, monitorPoint));
        }

        foreach (var point in current.MonitorPointList)
        {
            Add(AeroCommand.MonitorPoint, $"Monitor point {point.Number}: SIO {point.Sio} input {point.Point} '{point.Name}'",
                MonitorPoint(scp, point.Number, point.Sio, point.Point));
        }

        // 114 — the same for control points; a relay that became a door lock loses its control point here.
        foreach (var controlPoint in staleControlPoints)
        {
            Add(AeroCommand.ControlPoint, $"Control point {controlPoint}: no longer used — unlinked", ClearControlPoint(scp, controlPoint));
        }

        foreach (var point in current.ControlPointList)
        {
            Add(AeroCommand.ControlPoint, $"Control point {point.Number}: SIO {point.Sio} relay {point.Point} '{point.Name}', pulse {point.PulseSeconds} s",
                ControlPoint(scp, point.Number, point.Sio, point.Point, point.PulseSeconds));
        }

        // 115 — ACR numbers no longer used (removed access point or exit reader): every link −1, disabled.
        foreach (var acr in staleAcrs)
        {
            Add(AeroCommand.AccessControlReader, $"ACR {acr}: no longer used — links removed, disabled", AccessControlReaderCommand.Cleared(scp, acr));
        }

        // 115 — doors; a door with an exit reader adds its paired exit ACR right after the entry ACR.
        foreach (var door in doors)
        {
            var heldOpen = $"held open {door.HeldOpenSeconds} s = {AccessControlReaderCommand.HeldOpenUnits(door.HeldOpenSeconds)} × 2 s";
            if (door.ExitAcrNumber is { } exitAcr && door.ExitReader is { } exitReader)
            {
                Add(AeroCommand.AccessControlReader,
                    $"Door {door.Number} '{door.Name}' — entry ACR {door.Number}, paired with exit ACR {exitAcr}; {door.AccessMode}, {heldOpen}; {cardFormatText}",
                    AccessControlReaderCommand.Entry(scp, door, cardFormatMask));
                Add(AeroCommand.AccessControlReader,
                    $"Door {door.Number} '{door.Name}' — exit ACR {exitAcr} (reads only; entry ACR {door.Number} opens the door); {door.EffectiveExitAccessMode}; {cardFormatText}",
                    AccessControlReaderCommand.Exit(scp, door, exitAcr, exitReader, cardFormatMask));
            }
            else
            {
                Add(AeroCommand.AccessControlReader,
                    $"Door {door.Number} '{door.Name}' — ACR {door.Number}; {door.AccessMode}, {heldOpen}; {cardFormatText}",
                    AccessControlReaderCommand.Entry(scp, door, cardFormatMask));
            }
        }

        // 109 — boards enabled again, now fully configured.
        foreach (var sio in sios)
        {
            Add(AeroCommand.Sio, $"{Describe(sio)}{ScanOrderText(sio)} — enabled", SioCommand(scp, sio, enable: true));
        }

        // 308 — 115 default_mode applies only at the next warm start (SDK §8.2 field 33), so each ACR's mode is set
        // now; unused ACR numbers are disabled the same way.
        foreach (var acr in staleAcrs)
        {
            Add(AeroCommand.AcrMode, $"ACR {acr}: no longer used — disabled now", AcrMode(scp, acr, AcrModeDisabled));
        }

        foreach (var door in doors)
        {
            Add(AeroCommand.AcrMode, $"Door {door.Number} '{door.Name}' — ACR {door.Number} mode {door.AccessMode} now",
                AcrMode(scp, door.Number, (short)door.AccessMode));
            if (door.ExitAcrNumber is { } exitAcr && door.ExitReader is not null)
            {
                Add(AeroCommand.AcrMode, $"Door {door.Number} '{door.Name}' — exit ACR {exitAcr} mode {door.EffectiveExitAccessMode} now",
                    AcrMode(scp, exitAcr, (short)door.EffectiveExitAccessMode));
            }
        }

        // 1102 — card formats (spec §6.1: after the hardware, before schedules and access levels). Numbers an earlier
        // version defined and this one does not are disabled first (function_id 0, SDK §8.7.3).
        foreach (var number in staleCardFormats)
        {
            Add(AeroCommand.CardFormatter, $"Card format {number}: no longer used — disabled", CardFormatCommands.Clear(scp, number));
        }

        foreach (var format in cardFormats)
        {
            Add(AeroCommand.CardFormatter, $"Card format {format.Number} '{format.Name}' — {CardFormatText(format)}",
                CardFormatCommands.Define(scp, format));
        }

        // The hash covers the configuration only, so it is computed before the finish phase (1852 carries it).
        var commandHash = Hash(commands.Where(command => command.Phase == ScpCommandPhase.Configuration));

        // ── Finish: only after every configuration command came back OK; 303 in every outcome. ──
        phase = ScpCommandPhase.Finish;
        var marker = new ConfigMarker(snapshot.Version, commandHash);
        AddText(AeroCommand.RemoteMemoryWrite, $"Allocate {ConfigMarker.AreaSize} bytes of Remote Memory Storage for the config marker",
            ProvisioningCommands.MarkerAllocateText(scp));
        AddText(AeroCommand.RemoteMemoryWrite,
            $"Write the config marker {marker} — last, so a failed run keeps the old marker",
            ProvisioningCommands.MarkerWriteText(scp, marker));
        Add(AeroCommand.DualPortControl, "Save the host database (configuration + marker) to flash",
            ProvisioningCommands.SaveToFlash(scp, ProvisioningCommands.SaveHostDatabase));
        Add(AeroCommand.DualPortControl, "Save the card database to flash",
            ProvisioningCommands.SaveToFlash(scp, ProvisioningCommands.SaveCardDatabase));
        Add(AeroCommand.SetTransactionLogIndex, "Turn on event reporting from the last reported event (sent in every outcome)",
            ControllerSessionCommands.EnableTransactionReporting(scp));

        return new CompiledConfiguration(commands, commandHash);

        CC_SIO SioCommand(short scpNumber, SnapshotSio sio, bool enable, InputScanOrder? order = null) =>
            Sio(scpNumber, sio.Number, HardwareCatalog.For(sio.Model), PortOf(sio.Port).Msp1Number, sio.Address, enable,
                InputScanOrders.FlagsFor(order ?? scanOrders[sio.Number]));

        string ScanOrderText(SnapshotSio sio) => scanOrders[sio.Number] switch
        {
            InputScanOrder.Reversed => ", inputs high-to-low (exit button before door contact)",
            InputScanOrder.Conflict => ", inputs low-to-high (doors wired in both orders)",
            _ => string.Empty,
        };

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

    /// <summary>
    /// <c>osdp_flags</c> = baud code + address × 32, plus for Secure Channel 128 and "no discover" 8 — the combination
    /// in HID's sample 04_four_osdp_readers (140 / 172); the reader is then paired with 308 mode 29 (Link reader).
    /// </summary>
    private static short OsdpFlags(SnapshotReader reader) =>
        (short)((int)reader.OsdpBaudRate + (reader.OsdpAddress * OsdpAddressShift)
            + (reader.SecureChannel ? OsdpSecureChannelFlag + OsdpNoDiscoverFlag : 0));

    private static string CardFormatText(SnapshotCardFormat format) =>
        $"Wiegand {format.Bits} bits, "
        + (format.FacilityLength > 0 ? $"facility code {format.FacilityLength} bits at {format.FacilityStart}" : "no facility code")
        + (format.FacilityCode >= 0 ? $" = {format.FacilityCode}" : ", not checked")
        + $", card number {format.CardNumberLength} bits at {format.CardNumberStart}"
        + (format.IssueCodeLength > 0 ? $", issue code {format.IssueCodeLength} bits at {format.IssueCodeStart}" : string.Empty)
        + (format.EvenParityLength + format.OddParityLength > 0 ? ", with parity" : ", no parity")
        + (format.Offset != 0 ? $", offset {format.Offset}" : string.Empty);

    private static string ReaderText(SnapshotReader reader) => reader.Interface == ReaderInterface.Osdp
        ? $"OSDP address {reader.OsdpAddress}, {reader.OsdpBaudRate}{(reader.SecureChannel ? ", secure channel" : string.Empty)}"
        : $"Wiegand{(reader.HasKeypad ? " with keypad" : string.Empty)}";

    /// <summary>
    /// Command 109 input order per SIO (SDK §6.3.1; <see cref="InputScanOrders"/>): decided from the doors whose contact
    /// and exit button are both on that SIO.
    /// </summary>
    private static Dictionary<short, InputScanOrder> ScanOrders(IReadOnlyList<SnapshotSio> sios, IReadOnlyList<SnapshotDoor> doors) =>
        sios.ToDictionary(
            sio => sio.Number,
            sio => InputScanOrders.Decide(doors
                .Where(door => door.DoorContact?.Sio == sio.Number && door.ExitButton?.Sio == sio.Number)
                .Select(door => (door.DoorContact!.Number, door.ExitButton!.Number))));

    /// <summary>The shared rule (<see cref="ScpPointNumbering"/>): the activity log reads source numbers back with it.</summary>
    private static Dictionary<short, int> Offsets(IEnumerable<SnapshotSio> sios, Func<SioModelSpec, int> count) =>
        ScpPointNumbering.Offsets(sios, count);

    private static List<short> Stale(IEnumerable<short> earlier, IReadOnlySet<short> current) =>
        earlier.Where(number => !current.Contains(number)).Distinct().Order().ToList();

    /// <summary>A monitor or control point: its number and the SIO point it is linked to.</summary>
    private sealed record PlannedPoint(short Number, short Sio, short Point, string Name, short PulseSeconds);

    /// <summary>
    /// The numbered objects one version puts on the controller, derived with the same rules for every version so the
    /// current one can be compared with earlier ones:
    /// <list type="bullet">
    /// <item>113 / 114 are numbered by position among all inputs / relays of the controller (step-4-sdk-commands.md §6.3).</item>
    /// <item>Monitor points: monitored inputs that are not a door contact or exit button — the door's ACR reports
    /// those itself (9:x / 8:x), a monitor point would report every door cycle again as 7:x.</item>
    /// <item>Control points: relays that do not lock a door — the door's ACR drives those.</item>
    /// <item>ACRs: each door's number plus its paired exit ACR.</item>
    /// </list>
    /// </summary>
    private sealed record Footprint(
        IReadOnlyDictionary<short, SnapshotSio> Sios,
        IReadOnlySet<SnapshotPointRef> OsdpReaders,
        IReadOnlyList<PlannedPoint> MonitorPointList,
        IReadOnlyList<PlannedPoint> ControlPointList,
        IReadOnlySet<short> Acrs,
        IReadOnlySet<short> CardFormats)
    {
        public IReadOnlySet<short> MonitorPoints { get; } = MonitorPointList.Select(point => point.Number).ToHashSet();
        public IReadOnlySet<short> ControlPoints { get; } = ControlPointList.Select(point => point.Number).ToHashSet();

        public static Footprint Of(ScpConfigurationSnapshot snapshot)
        {
            var sios = snapshot.Sios.OrderBy(sio => sio.Number).ToList();
            var inputOffsets = Offsets(sios, model => model.Inputs);
            var outputOffsets = Offsets(sios, model => model.Outputs);
            var doorInputs = snapshot.Doors.SelectMany(door => new[] { door.DoorContact, door.ExitButton })
                .OfType<SnapshotPointRef>().ToHashSet();
            var doorLocks = snapshot.Doors.Select(door => door.Lock).ToHashSet();

            var monitorPoints = sios
                .SelectMany(sio => sio.Inputs
                    .Where(input => input.Monitored && !doorInputs.Contains(new SnapshotPointRef(sio.Number, input.Number)))
                    .OrderBy(input => input.Number)
                    .Select(input => new PlannedPoint((short)(inputOffsets[sio.Number] + input.Number), sio.Number, input.Number, input.Name, 0)))
                .ToList();
            var controlPoints = sios
                .SelectMany(sio => sio.Outputs
                    .Where(output => !doorLocks.Contains(new SnapshotPointRef(sio.Number, output.Number)))
                    .OrderBy(output => output.Number)
                    .Select(output => new PlannedPoint((short)(outputOffsets[sio.Number] + output.Number), sio.Number, output.Number, output.Name, output.PulseSeconds)))
                .ToList();
            var acrs = snapshot.Doors
                .SelectMany(door => door.ExitAcrNumber is { } exit && door.ExitReader is not null ? new[] { door.Number, exit } : [door.Number])
                .ToHashSet();
            var osdpReaders = snapshot.Readers
                .Where(reader => reader.Interface == ReaderInterface.Osdp)
                .Select(reader => new SnapshotPointRef(reader.Sio, reader.Number))
                .ToHashSet();

            var cardFormats = snapshot.EffectiveCardFormats.Select(format => format.Number).ToHashSet();

            return new Footprint(sios.ToDictionary(sio => sio.Number), osdpReaders, monitorPoints, controlPoints, acrs, cardFormats);
        }
    }

    private static string Hash(IEnumerable<CompiledCommand> commands) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', commands.Select(command => command.Text)))));
}
