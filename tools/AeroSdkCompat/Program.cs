// HID Aero SDK ↔ .NET 10 compatibility probe.
//
// Usage (the message pump runs until you press Q / Esc / Ctrl+C):
//   dotnet run                         offline checks + message pump
//   dotnet run -- --listen             also open the IP Client channel (44, port 3001) and wait for an X1100
//   dotnet run -- --listen --accept    additionally send 1107 when the ID report arrives (keeps the controller connected)
//   dotnet run -- --seconds 10         stop the pump automatically after 10 s instead of waiting for a key
//   dotnet run -- --ipserver 192.168.0.251   IP Server: 12 / 1013 / 207 to that address (SCP 9998, channel 1), then 208 / 015 / 014
//   dotnet run -- --ipserver 192.168.0.251 --read --out C:\temp\read.txt
//                                      bench test (2026-12-23): after the ID report, send READ-ONLY commands, never
//                                      1107 / 1105: 1853, 1703, 900, 402, 401, 1851, 1811-1814, 1707 / 1708. Prints
//                                      answered / refused / no reply per command and every reply's fields.
//   dotnet run -p:AeroSdkVersion=4.8.1.3 -- ...   test another driver build from lib/HIDAero/<version>/
//
// Command values follow docs/PROJECT_SPEC.md §5.3 / §6.3.

using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using HID.Aero.ScpdNet.Wrapper;

var options = ProbeOptions.Parse(args);
var results = new List<(string Step, bool Passed, string Detail)>();

// --out: everything printed also goes to this file.
StreamWriter? outFile = null;
if (options.OutPath is { } outPath)
{
    outFile = new StreamWriter(outPath, append: false) { AutoFlush = true };
    Console.SetOut(new TeeWriter(Console.Out, outFile));
    Console.WriteLine($"Output copied to {outPath} ({DateTime.Now:yyyy-MM-dd HH:mm:ss}).");
}

void Record(string step, bool passed, string detail)
{
    results.Add((step, passed, detail));
    var previousColor = Console.ForegroundColor;
    Console.ForegroundColor = passed ? ConsoleColor.Green : ConsoleColor.Red;
    Console.Write(passed ? "[PASS] " : "[FAIL] ");
    Console.ForegroundColor = previousColor;
    Console.WriteLine($"{step}: {detail}");
}

bool Run(string step, Func<string> action)
{
    try
    {
        Record(step, true, action());
        return true;
    }
    catch (Exception exception)
    {
        Record(step, false, $"{exception.GetType().Name}: {exception.Message}");
        return false;
    }
}

Console.WriteLine("=== HID Aero SDK compatibility probe ===");
Console.WriteLine();

// 1. Host environment
Run("Runtime", () =>
{
    if (!Environment.Is64BitProcess)
    {
        throw new PlatformNotSupportedException("Process is not 64-bit; HIDAeroNet64.dll requires x64.");
    }

    if (!OperatingSystem.IsWindows())
    {
        throw new PlatformNotSupportedException("The Aero driver is a Windows DLL.");
    }

    return $"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.ProcessArchitecture}, {RuntimeInformation.OSDescription}";
});

// 2. Managed wrapper
var baseDirectory = AppContext.BaseDirectory;
Run("Wrapper assembly", () =>
{
    var assembly = typeof(SCPDLL).Assembly;
    var targetFramework = assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName ?? "(no TargetFramework attribute)";
    var fileVersion = FileVersionInfo.GetVersionInfo(assembly.Location).FileVersion;
    return $"{assembly.GetName().Name} {assembly.GetName().Version} (file {fileVersion}), targets {targetFramework}";
});

// 3. Native driver load
var nativePath = Path.Combine(baseDirectory, "HIDAeroNet64.dll");
var nativeLoaded = Run("Native driver load", () =>
{
    if (!File.Exists(nativePath))
    {
        throw new FileNotFoundException("HIDAeroNet64.dll is not next to the executable.", nativePath);
    }

    var handle = NativeLibrary.Load(nativePath);
    return $"HIDAeroNet64.dll {FileVersionInfo.GetVersionInfo(nativePath).FileVersion} loaded (handle 0x{handle:X})";
});

if (!nativeLoaded)
{
    return Summarize();
}

// 4. P/Invoke through the wrapper (simple scalar return)
Run("P/Invoke scpGetDllVersion", () =>
{
    // Packed as one byte per part: 0x04070129 = 4.7.1.41
    var version = SCPDLL.scpGetDllVersion();
    return $"{(version >> 24) & 0xFF}.{(version >> 16) & 0xFF}.{(version >> 8) & 0xFF}.{version & 0xFF} (0x{version:X8})";
});

// 5. Structure-based command: marshals CC_SYS through scpCfgCmndEx (command 11)
var driverInitialized = Run("Struct marshalling cmd 11 (CC_SYS)", () =>
{
    var system = new CC_SYS
    {
        nPorts = 512,
        nScps = 512,
        nTimezones = 0,
        nHolidays = 0,
        bDirectMode = 1,
    };

    if (!new SCPConfig().scpCfgCmndEx((short)enCfgCmnd.enCcSystem, system))
    {
        throw new InvalidOperationException($"scpCfgCmndEx returned false. Post error: {SCPDLL.scpGetPostError()}");
    }

    return "System level specification accepted by driver";
});

if (!driverInitialized)
{
    return Summarize();
}

// 6. String-based command: open the IP Client listening channel (command 12)
var channelOpened = false;
if (options.Listen)
{
    channelOpened = Run("String command cmd 12 (IP Client channel)", () =>
    {
        const string command = "012 44 7 3001 0 4000 10000 \"\" 0";
        if (!SCPDLL.scpConfigCommand(command))
        {
            throw new InvalidOperationException($"scpConfigCommand returned false. Post error: {SCPDLL.scpGetPostError()}");
        }

        return $"Listening on TCP 3001, channel 44 ({command})";
    });
}

// 6b. IP Server (step 4e): the same structures the Gateway posts — 12 (cType 4) → 1013 (CC_NEWSCP_LN) → 207. The driver then
// dials the controller every 15 s; CommStatus replies show whether it answers.
const short ProbeIpServerScp = 9998;
const short ProbeIpServerChannel = 1;
var ipServerAttached = false;
if (options.IpServerHost is { } ipServerHost)
{
    ipServerAttached = Run("IP Server cmds 12 / 1013 / 207 (structures)", () =>
    {
        Post(enCfgCmnd.enCcCreateChannel, new CC_CHANNEL
        {
            nChannelId = ProbeIpServerChannel, cType = 4, cPort = 0, baud_rate = 0, timer1 = 3000, timer2 = 15000, cModemId = null!, cRTSMode = 0,
        });
        Post(enCfgCmnd.enCcCreateScpLn, new CC_NEWSCP_LN
        {
            nSCPId = ProbeIpServerScp, address = 0, nCommAccess = 4 + 256, e_max = 3, poll_delay = 5000,
            cCommString = Chars(ipServerHost, 128), cPswdString = Chars("", 16), offline_time = 15000,
            nAltPortEnable = 0, nAltPortCommAccess = 0, nAltPortE_max = 0, nAltPortPoll_delay = 0, cAltPortCommString = Chars("", 128),
        });
        Post(enCfgCmnd.enCcAttachScp, new CC_ATTACHSCP { nSCPId = ProbeIpServerScp, nChannelId = ProbeIpServerChannel, nToAltPort = 0 });
        return $"SCP {ProbeIpServerScp} on channel {ProbeIpServerChannel} dialling \"{ipServerHost}\"";
    });
}

// 7. Message pump: GetMessage marshals the large SCPReply union — the riskiest part for .NET (Core) compatibility.
var stopHint = options.AutoStopSeconds > 0
    ? $"stops automatically after {options.AutoStopSeconds}s (or press Q / Esc / Ctrl+C)"
    : "press Q / Esc / Ctrl+C to stop";
Console.WriteLine();
Console.WriteLine(channelOpened
    ? $"Waiting for an X1100 in IP Client mode (host IP = this PC, port 3001) — {stopHint}."
    : $"Message pump running — {stopHint}.");

var messageCount = 0;
var idReportSeen = false;
ReadSession? readSession = null;
using var cancellation = options.AutoStopSeconds > 0
    ? new CancellationTokenSource(TimeSpan.FromSeconds(options.AutoStopSeconds))
    : new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

var pumpOk = Run("Message pump (SCPReplyMessage.GetMessage)", () =>
{
    while (!cancellation.IsCancellationRequested)
    {
        if (StopKeyPressed())
        {
            break;
        }

        var message = new SCPReplyMessage();
        if (message.GetMessage())
        {
            messageCount++;
            Console.WriteLine($"    <- {Describe(message)}");

            if (message.ReplyType == (int)enSCPReplyType.enSCPReplyIDReport && readSession is { IsActive: true })
            {
                readSession.OnReply(message);  // the answer to 401
            }
            else if (message.ReplyType == (int)enSCPReplyType.enSCPReplyIDReport)
            {
                idReportSeen = true;
                if (options.Accept)
                {
                    AcceptController(message.SCPId);
                }

                if (options.SimulateCard is { } simulatedCard && ipServerAttached)
                {
                    // Bench test 2026-12-23: 303 -2 (report events from the last reported one), then one host-simulated
                    // card read on ACR 0 (SDK §8.17). The controller processes it exactly like a read from the reader.
                    var scp = message.SCPId;
                    foreach (var text in new[]
                    {
                        $"303 {scp} -2",
                        $"331 {scp} 1 0 -1 {options.SimulateFormat} 0 {simulatedCard} 0",
                    })
                    {
                        Console.WriteLine($"    -> {text} ({(SCPDLL.scpConfigCommand(text) ? "posted" : $"post failed, error {SCPDLL.scpGetPostError()}")})");
                        Thread.Sleep(1500);
                    }
                }

                if (options.Read && readSession is null && ipServerAttached)
                {
                    Console.WriteLine();
                    Console.WriteLine("    === Full ID report ===");
                    ReplyDump.Print(message);
                    readSession = new ReadSession((short)message.SCPId, options.ReadRound);
                    Console.WriteLine();
                    Console.WriteLine($"    === Read-only test: {readSession.Count} commands, no 1107 / 1105 ===");
                    readSession.SendNext();
                }
            }
            else if (readSession is { IsActive: true })
            {
                readSession.OnReply(message);
            }
            else if (options.SimulateCard is not null && message.ReplyType is (int)enSCPReplyType.enSCPReplyTransaction or (int)enSCPReplyType.enSCPReplyNAK)
            {
                ReplyDump.Print(message);
            }
        }

        if (readSession is { IsActive: true })
        {
            readSession.Tick();
        }
        else if (readSession is { IsActive: false, SummaryPrinted: false })
        {
            readSession.PrintSummary();
            if (options.AutoStopSeconds == 0)
            {
                break;
            }
        }

        Thread.Sleep(20);
    }

    return $"{messageCount} message(s) received without marshalling errors";
});

if (options.Listen)
{
    Record("Controller handshake", idReportSeen, idReportSeen
        ? "CommStatus + ID report received from controller"
        : "No ID report received (no controller connected, or controller not configured for IP Client to this host)");
}

if (ipServerAttached)
{
    Run("IP Server cmds 208 / 015 / 014 (remove)", () =>
    {
        Post(enCfgCmnd.enCcDetachScp, new CC_ATTACHSCP { nSCPId = ProbeIpServerScp, nChannelId = ProbeIpServerChannel, nToAltPort = 0 });
        Post(enCfgCmnd.enCcDeleteScp, new CC_NEWSCP
        {
            nSCPId = ProbeIpServerScp, cCommString = Chars("", 32), cPswdString = Chars("", 16), cAltPortCommString = Chars("", 32),
        });
        Post(enCfgCmnd.enCcDeleteChannel, new CC_CHANNEL { nChannelId = ProbeIpServerChannel, cModemId = null! });
        return "Detached, SCP and channel deleted";
    });
}

// 8. Shutdown (command 203)
Run("Shutdown cmd 203", () =>
{
    SCPDLL.scpConfigCommand("203 0");
    return "Driver channels closed";
});

_ = pumpOk;
return Summarize();

int Summarize()
{
    Console.WriteLine();
    var failed = results.Count(result => !result.Passed);
    Console.WriteLine(failed == 0
        ? $"RESULT: COMPATIBLE — all {results.Count} checks passed."
        : $"RESULT: {failed} of {results.Count} checks failed.");
    return failed == 0 ? 0 : 1;
}

static void Post(enCfgCmnd command, IConfigCommand payload)
{
    if (!new SCPConfig().scpCfgCmndEx((short)command, payload))
    {
        throw new InvalidOperationException($"{command} refused by the driver. Post error: {SCPDLL.scpGetPostError()}");
    }
}

static char[] Chars(string value, int length)
{
    var chars = new char[length];
    value.CopyTo(0, chars, 0, Math.Min(value.Length, length - 1));
    return chars;
}

static bool StopKeyPressed()
{
    // Key polling only works with an interactive console; otherwise rely on Ctrl+C or --seconds.
    if (Console.IsInputRedirected || !Console.KeyAvailable)
    {
        return false;
    }

    return Console.ReadKey(intercept: true).Key is ConsoleKey.Q or ConsoleKey.Escape;
}

static string Describe(SCPReplyMessage message)
{
    return message.ReplyType switch
    {
        (int)enSCPReplyType.enSCPReplyCommStatus =>
            $"CommStatus SCP-{message.SCPId} channel {message.comm.nChannelId} status {message.comm.status} error {message.comm.error_code} primary {message.comm.previous_primary_comm}->{message.comm.current_primary_comm}",
        (int)enSCPReplyType.enSCPReplyIDReport =>
            $"IDReport SCP-{message.SCPId} device {message.id.device_id} fw {message.id.sft_rev_major}.{message.id.sft_rev_minor} serial {message.id.serial_number} scp_id {message.id.scp_id} tls {message.id.tls_status} dip {message.id.dip_switch_current} db {message.id.db_active}/{message.id.db_max}",
        (int)enSCPReplyType.enSCPReplyCmndStatus =>
            $"CmndStatus SCP-{message.SCPId} status {message.cmnd_sts.status} seq {message.cmnd_sts.sequence_number}",
        (int)enSCPReplyType.enSCPReplyNAK =>
            $"NAK SCP-{message.SCPId} reason {message.nak.reason} command {message.nak.command}",
        (int)enSCPReplyType.enSCPReplyTransaction =>
            $"Transaction SCP-{message.SCPId} #{message.tran.ser_num} [{message.tran.tran_type}:{message.tran.tran_code}] source {message.tran.source_type}-{message.tran.source_number}",
        _ => $"ReplyType {message.ReplyType} SCP-{message.SCPId}",
    };
}

static void AcceptController(int scpId)
{
    // Command 1107 within 15 s keeps an IP Client controller connected (docs/PROJECT_SPEC.md §5.3, values §6.3: UTC+3, no DST).
    var command = $"1107 0 {scpId} 0 0 0 0 3 60000 32 615 388 64 255 1000 1000 -10800 0 255 100 0 10000 0 1 0 0";
    var posted = SCPDLL.scpConfigCommand(command);
    Console.WriteLine($"    -> {command} ({(posted ? "posted" : "post failed")})");
}

/// <param name="AutoStopSeconds">0 = run the message pump until the user stops it.</param>
/// <param name="IpServerHost">1013 address string ("192.168.0.251", or "192.168.0.251.3333" for another port); null = no IP Server test.</param>
/// <param name="Read">With --ipserver: the read-only test after the ID report.</param>
/// <param name="OutPath">Copy of the console output; null = console only.</param>
/// <param name="ReadRound">--read-round 1 | 2 | 0 (0 = all, default).</param>
/// <param name="SimulateCard">--simulate-card &lt;number&gt;: one 331 on ACR 0 after the ID report (with --ipserver).</param>
/// <param name="SimulateFormat">--format &lt;n&gt;: card format number for 331 (default 1 = H10301 26-bit, facility not checked).</param>
internal sealed record ProbeOptions(bool Listen, bool Accept, int AutoStopSeconds, string? IpServerHost, bool Read = false, string? OutPath = null, int ReadRound = 0,
    long? SimulateCard = null, int SimulateFormat = 1)
{
    public static ProbeOptions Parse(string[] args)
    {
        var autoStopSeconds = 0;
        var secondsIndex = Array.IndexOf(args, "--seconds");
        if (secondsIndex >= 0 && secondsIndex + 1 < args.Length && int.TryParse(args[secondsIndex + 1], out var seconds) && seconds > 0)
        {
            autoStopSeconds = seconds;
        }

        var ipServerIndex = Array.IndexOf(args, "--ipserver");
        var ipServerHost = ipServerIndex >= 0 && ipServerIndex + 1 < args.Length ? args[ipServerIndex + 1] : null;

        var outIndex = Array.IndexOf(args, "--out");
        var outPath = outIndex >= 0 && outIndex + 1 < args.Length ? args[outIndex + 1] : null;

        var roundIndex = Array.IndexOf(args, "--read-round");
        var round = roundIndex >= 0 && roundIndex + 1 < args.Length && int.TryParse(args[roundIndex + 1], out var parsed) ? parsed : 0;

        var cardIndex = Array.IndexOf(args, "--simulate-card");
        long? card = cardIndex >= 0 && cardIndex + 1 < args.Length && long.TryParse(args[cardIndex + 1], out var parsedCard) ? parsedCard : null;
        var formatIndex = Array.IndexOf(args, "--format");
        var format = formatIndex >= 0 && formatIndex + 1 < args.Length && int.TryParse(args[formatIndex + 1], out var parsedFormat) ? parsedFormat : 1;

        return new ProbeOptions(args.Contains("--listen"), args.Contains("--accept"), autoStopSeconds, ipServerHost, args.Contains("--read"), outPath, round,
            card, format);
    }
}

/// <summary>
/// Read-only bench test (2026-12-23): one command at a time, each waiting up to <see cref="ReplyWait"/> for its reply.
/// Nothing here writes to the controller: no 1107 / 1105 / 318 / 302 / 1852 / 303.
/// </summary>
internal sealed class ReadSession
{
    private static readonly TimeSpan ReplyWait = TimeSpan.FromSeconds(5);

    // SDK §14.9 structure IDs (26 / 27 are HID-internal and skipped).
    private static readonly (short Id, string Name)[] Structures =
    [
        (1, "Transactions"), (2, "Time zones"), (3, "Holidays"), (4, "MSP1 ports"), (5, "SIOs"), (6, "Monitor points"),
        (7, "Control points"), (8, "ACRs"), (9, "Access levels"), (10, "Triggers"), (11, "Procedures"), (12, "MP groups"),
        (13, "Areas"), (14, "Elevator access levels"), (15, "Cardholder database"), (20, "Flash specs"), (21, "Build sequence"),
        (22, "Flash save status"), (23, "Host config memory (block 1)"), (24, "Card database memory (block 2)"),
        (33, "Web logins"), (35, "File system"),
    ];

    private readonly List<(string Name, Action Post)> _steps;
    private readonly List<string> _outcomes = [];
    private int _index = -1;
    private DateTime _sentAt;
    private bool _acknowledged;
    private int _ackReplies;
    private int _failedStatus;
    private DateTime _lastDataAt;
    private static readonly TimeSpan MoreRepliesGrace = TimeSpan.FromMilliseconds(1500);
    private readonly List<string> _replies = [];

    /// <param name="round">1 = the first 20 reads (2026-12-23 morning); 2 = all remaining read-only commands; 0 = both.</param>
    public ReadSession(short scp, int round = 1)
    {
        var structIds = new short[32];
        for (var i = 0; i < Structures.Length; i++)
        {
            structIds[i] = Structures[i].Id;
        }

        CC_READ Read(short first, short count) => new() { nScpID = scp, nFirst = first, nCount = count };
        CC_WEB_CONFIG_READ Web(short type) => new() { scp_number = scp, read_type = type };

        // Round 2: every other read-only command in the SDK PDF / wrapper. Left out on purpose:
        // 333 (diagnostic: codes 0 / 1 / 4 crash, bulk-erase or reboot), 1820 types 1 / 2 (clear counters), 1852 (writes RMS),
        // 213 / 301 / 341 (reset / reboot), all 1xx / 3xxx / 8304 / 9xx-write configuration commands.
        List<(string Name, Action Post)> round2 =
        [
            ("403 SIO comm driver (MSP1) status", () => Post(enCfgCmnd.enCcMsp1Srq, new CC_MSP1SRQ { scp_number = scp })),
            ("404 SIO status, SIOs 0-1 (0 = on-board IO)", () => Post(enCfgCmnd.enCcSioSrq, new CC_SIOSRQ { scp_number = scp, first = 0, count = 2 })),
            ("405 monitor point status, 0-7", () => Post(enCfgCmnd.enCcMpSrq, new CC_MPSRQ { scp_number = scp, first = 0, count = 8 })),
            ("406 control point status, 0-3", () => Post(enCfgCmnd.enCcCpSrq, new CC_CPSRQ { scp_number = scp, first = 0, count = 4 })),
            ("407 ACR status, 0-1", () => Post(enCfgCmnd.enCcAcrSrq, new CC_ACRSRQ { scp_number = scp, first = 0, count = 2 })),
            ("408 time zone status, 1-2", () => Post(enCfgCmnd.enCcTzSrq, new CC_TZSRQ { scp_number = scp, first = 1, count = 2 })),
            ("409 trigger variable status, 0-1", () => Post(enCfgCmnd.enCcTvSrq, new CC_TVSRQ { scp_number = scp, first = 0, count = 2 })),
            ("411 monitor point group status, 0", () => Post(enCfgCmnd.enCcMpgSrq, new CC_MPGSRQ { scp_number = scp, first = 0, count = 1 })),
            ("412 area status, 0-1", () => Post(enCfgCmnd.enCcAreaSrq, new CC_AREASRQ { scp_number = scp, first = 0, count = 2 })),
            ("415 SIO relay counters, SIO 0", () => Post(enCfgCmnd.enCcSioRelayCtSrq, new CC_SIO_RLYCT_SRQ { scp_number = scp, sio_number = 0 })),
            ("416 elevator relay info, ACR 0", () => Post(enCfgCmnd.enCcElevRelayInfo, new CC_ELEV_RELAY_INFO { nScpID = scp, first = 0, count = 1 })),
            ("417 HID manufacturing info, SIO 0", () => Post(enCfgCmnd.enCcHidMfgInfo, new CC_SIO_HID_MFG_INFO_SRQ { scp_number = scp, sio_number = 0 })),
            ("1709 read card record (-1 = next)", () => Post(enCfgCmnd.enCcRdAdbCard, Read(-1, 1))),
            ("1710 read access exception list (-1 = next)", () => Post(enCfgCmnd.enCcRdAccExcpt, Read(-1, 1))),
            ("1815 read trigger 0", () => Post(enCfgCmnd.enCcRdTrgr, Read(0, 1))),
            ("1820 trigger activation summary, trigger 0, type 0 (read only, no clear)", () => Post(enCfgCmnd.enCcBatchTrans, new CC_BATCH_TRANS { nScpID = scp, trigNumber = 0, actType = 0 })),
            ("1856 certificate info, type 0 host comm", () => Post(enCfgCmnd.enCcCertInfo, new CC_CERT_INFO { nScpID = scp, certType = 0 })),
            ("1856 certificate info, type 1 peer", () => Post(enCfgCmnd.enCcCertInfo, new CC_CERT_INFO { nScpID = scp, certType = 1 })),
            ("1856 certificate info, type 9 web server", () => Post(enCfgCmnd.enCcCertInfo, new CC_CERT_INFO { nScpID = scp, certType = 9 })),
            ("219 file info, type 4 (OSDP reader files)", () => PostText($"219 {scp} 4")),  // no CC_FS_FILE_INFO in wrapper 4.7.1.32: text form
            ("2252 web login info, standard user 1", () => Post(enCfgCmnd.enCcScpLoginUsers, new CC_SCP_LOGIN_USERS { scp_number = scp, userType = 0, userIndex = 1 })),
            ("2252 web login info, SNMP user 1", () => Post(enCfgCmnd.enCcScpLoginUsers, new CC_SCP_LOGIN_USERS { scp_number = scp, userType = 4, userIndex = 1 })),
        ];

        List<(string Name, Action Post)> round1 =
        [
            ("1853 structure status (all areas)", () => Post(enCfgCmnd.enCcStrSRq, new CC_STRSRQ { nScpID = scp, nListLength = (short)Structures.Length, nStructId = structIds })),
            ("1703 read access database spec (= its 1105; undocumented in the SDK PDF)", () => Post(enCfgCmnd.enCcRdAdbSpec, Read(0, 1))),
            ("402 transaction log status", () => Post(enCfgCmnd.enCcTranSrq, new CC_TRANSRQ { scp_number = scp })),
            ("900 3 web config: host comm primary", () => Post(enCfgCmnd.enCcWebConfigRead, Web(3))),
            ("900 7 web config: auto-save", () => Post(enCfgCmnd.enCcWebConfigRead, Web(7))),
            ("900 2 web config: network", () => Post(enCfgCmnd.enCcWebConfigRead, Web(2))),
            ("900 9 web config: time server", () => Post(enCfgCmnd.enCcWebConfigRead, Web(9))),
            ("900 1 web config: home notes", () => Post(enCfgCmnd.enCcWebConfigRead, Web(1))),
            ("900 5 web config: session timer", () => Post(enCfgCmnd.enCcWebConfigRead, Web(5))),
            ("900 6 web config: web connection", () => Post(enCfgCmnd.enCcWebConfigRead, Web(6))),
            ("900 8 web config: network diagnostics", () => Post(enCfgCmnd.enCcWebConfigRead, Web(8))),
            ("900 12 web config: diagnostic mode", () => Post(enCfgCmnd.enCcWebConfigRead, Web(12))),
            ("1851 RMS read, block 0", () => Post(enCfgCmnd.enCcMemRead, Read(0, 1))),
            ("1813 read ACR 0 configuration", () => Post(enCfgCmnd.enCcRdACR, Read(0, 1))),
            ("1814 read access level 1", () => Post(enCfgCmnd.enCcRdAlvl, Read(1, 1))),
            ("1811 read monitor point 0", () => Post(enCfgCmnd.enCcRdMP, Read(0, 1))),
            ("1812 read control point 0", () => Post(enCfgCmnd.enCcRdCP, Read(0, 1))),
            ("1707 read time zone 1", () => Post(enCfgCmnd.enCcRdTimezone, Read(1, 1))),
            ("1708 read holiday 0", () => Post(enCfgCmnd.enCcRdHoliday, Read(0, 1))),
            ("401 ID report request", () => Post(enCfgCmnd.enCcIDRequest, new CC_IDREQUEST { scp_number = scp })),
        ];

        _steps = round switch
        {
            1 => round1,
            2 => round2,
            _ => [.. round1, .. round2],
        };
    }

    public int Count => _steps.Count;

    public bool IsActive => _index >= 0 && _index < _steps.Count;

    public bool SummaryPrinted { get; private set; }

    public void SendNext()
    {
        _index++;
        _replies.Clear();
        _acknowledged = false;
        _ackReplies = 0;
        _failedStatus = 0;
        if (!IsActive)
        {
            return;
        }

        var (name, post) = _steps[_index];
        Console.WriteLine();
        Console.WriteLine($"    -> [{_index + 1}/{_steps.Count}] {name}");
        _sentAt = DateTime.UtcNow;
        try
        {
            post();
        }
        catch (Exception exception)
        {
            Finish($"NOT SENT — the driver refused the post: {exception.Message}");
        }
    }

    public void OnReply(SCPReplyMessage message)
    {
        switch (message.ReplyType)
        {
            case (int)enSCPReplyType.enSCPReplyCommStatus:
                if (message.comm.status != 2)
                {
                    Finish($"CONNECTION LOST (comm status {message.comm.status}, error {message.comm.error_code}) — remaining commands not sent");
                    _index = _steps.Count;
                }

                return;

            case (int)enSCPReplyType.enSCPReplyTransaction:
                return;

            case (int)enSCPReplyType.enSCPReplyCmndStatus:
                ReplyDump.Print(message);
                if (message.cmnd_sts.status == 1)
                {
                    _acknowledged = true;
                    return;
                }

                // A refusal comes as two replies: this failed status, then the NAK with the reason. Wait for the NAK,
                // otherwise it would be counted against the next command.
                _failedStatus = message.cmnd_sts.status;
                return;

            case (int)enSCPReplyType.enSCPReplyNAK:
                ReplyDump.Print(message);
                Finish($"REFUSED — NAK reason {message.nak.reason}, data {message.nak.data}, description code {message.nak.description_code}");
                return;

            case (int)enSCPReplyType.enSCPReplyACK:
                // A plain ACK may come before the data reply: keep waiting until the data or the timeout.
                ReplyDump.Print(message);
                _ackReplies++;
                return;

            default:
                // Some commands answer with several replies (one per SIO / point / file): collect them for a short grace time.
                ReplyDump.Print(message);
                _replies.Add(ReplyDump.TypeName(message.ReplyType));
                _lastDataAt = DateTime.UtcNow;
                return;
        }
    }

    public void Tick()
    {
        if (!IsActive)
        {
            return;
        }

        var now = DateTime.UtcNow;
        if (_replies.Count > 0 && now - _lastDataAt > MoreRepliesGrace)
        {
            var grouped = _replies.GroupBy(name => name).Select(group => group.Count() > 1 ? $"{group.Key} ×{group.Count()}" : group.Key);
            Finish($"ANSWERED — {string.Join(", ", grouped)}");
        }
        else if (_replies.Count == 0 && now - _sentAt > ReplyWait)
        {
            Finish(_failedStatus != 0
                ? $"REFUSED — command status {_failedStatus}, no NAK reason received"
                : _ackReplies > 0
                ? $"ACK ONLY — command status OK and a plain ACK, no data within {ReplyWait.TotalSeconds:F0} s"
                : _acknowledged
                    ? $"ACCEPTED (command status OK) but NO DATA REPLY within {ReplyWait.TotalSeconds:F0} s"
                    : $"NO REPLY within {ReplyWait.TotalSeconds:F0} s");
        }
    }

    public void PrintSummary()
    {
        SummaryPrinted = true;
        Console.WriteLine();
        Console.WriteLine("    === Read-only test summary ===");
        foreach (var line in _outcomes)
        {
            Console.WriteLine($"    {line}");
        }
    }

    private void Finish(string outcome)
    {
        if (!IsActive)
        {
            return;
        }

        var line = $"[{_index + 1}] {_steps[_index].Name}: {outcome}";
        _outcomes.Add(line);
        Console.WriteLine($"    == {line}");
        SendNext();
    }

    private static void Post(enCfgCmnd command, IConfigCommand payload)
    {
        if (!new SCPConfig().scpCfgCmndEx((short)command, payload))
        {
            throw new InvalidOperationException($"post error {SCPDLL.scpGetPostError()}");
        }
    }

    private static void PostText(string command)
    {
        if (!SCPDLL.scpConfigCommand(command))
        {
            throw new InvalidOperationException($"post error {SCPDLL.scpGetPostError()}");
        }
    }

    public static string StructureName(int id) =>
        Structures.FirstOrDefault(structure => structure.Id == id).Name ?? $"type {id}";
}

/// <summary>Prints every public field of the reply's own structure, so nothing the controller sent is hidden.</summary>
internal static class ReplyDump
{
    private static readonly Dictionary<string, string> FieldByReply = new()
    {
        ["enSCPReplyIDReport"] = "id", ["enSCPReplyStrStatus"] = "str_sts", ["enSCPReplyMemRead"] = "mem_read",
        ["enSCPReplyTranStatus"] = "tran_sts", ["enSCPReplyCmndStatus"] = "cmnd_sts", ["enSCPReplyNAK"] = "nak",
        ["enSCPReplyAdbs"] = "adbs", ["enSCPReplyACR"] = "acr", ["enSCPReplyAlvl"] = "alvl", ["enSCPReplyMP"] = "mp",
        ["enSCPReplyCP"] = "cp", ["enSCPReplyTimezone"] = "tz", ["enSCPReplyHoliday"] = "hldy",
        ["enSCPReplyWebConfigNotes"] = "web_notes", ["enSCPReplyWebConfigNetwork"] = "web_network",
        ["enSCPReplyWebConfigHostCommPrim"] = "web_host_comm_prim", ["enSCPReplyWebConfigSessionTmr"] = "web_session_tmr",
        ["enSCPReplyWebConfigWebConn"] = "web_conn", ["enSCPReplyWebConfigAutoSave"] = "web_auto_save",
        ["enSCPReplyWebConfigNetDiag"] = "web_net_diag", ["enSCPReplyWebConfigTimeServer"] = "web_time_server",
        ["enSCPReplyWebConfigDiagnostics"] = "web_diagnostics",
        ["enSCPReplySrMsp1Drvr"] = "sts_drvr", ["enSCPReplySrSio"] = "sts_sio", ["enSCPReplySrMp"] = "sts_mp",
        ["enSCPReplySrCp"] = "sts_cp", ["enSCPReplySrAcr"] = "sts_acr", ["enSCPReplySrTz"] = "sts_tz", ["enSCPReplySrTv"] = "sts_tv",
        ["enSCPReplySrMpg"] = "sts_mpg", ["enSCPReplySrArea"] = "sts_area", ["enSCPReplySioRelayCounts"] = "sio_relay_counts",
        ["enSCPReplyElevRelayInfo"] = "elev_relay_info", ["enSCPHidMfgInfo"] = "hid_mfg_info", ["enSCPReplyCard"] = "adbc",
        ["enSCPReplyCard255FF"] = "adbc255FF", ["enSCPReplyAccException"] = "acc_excpt", ["enSCPReplyTrgr"] = "trgr",
        ["enSCPReplyTrgr128"] = "trgr128", ["enSCPReplyCertInfo"] = "cert_info", ["enSCPReplyFileInfo"] = "file_info",
        ["enSCPReplyLoginInfo"] = "login_info", ["enCcSioReply"] = "sio_reply", ["enSCPReplyTransaction"] = "tran",
    };

    public static string TypeName(int replyType) =>
        Enum.IsDefined(typeof(enSCPReplyType), replyType) ? ((enSCPReplyType)replyType).ToString() : $"reply type {replyType}";

    public static void Print(SCPReplyMessage message)
    {
        var typeName = TypeName(message.ReplyType);
        Console.WriteLine($"       {typeName} (type {message.ReplyType}) from SCP {message.SCPId}:");

        if (message.ReplyType == (int)enSCPReplyType.enSCPReplyStrStatus && message.str_sts is { } status)
        {
            Console.WriteLine($"         {"area",-32} {"records",12} {"record size",12} {"active",12}");
            foreach (var spec in (status.sStrSpec ?? []).Take(Math.Clamp((int)status.nListLength, 0, status.sStrSpec?.Length ?? 0)))
            {
                Console.WriteLine($"         {spec.nStrType + " " + ReadSession.StructureName(spec.nStrType),-32} {spec.nRecords,12:N0} {spec.nRecSize,12:N0} {spec.nActive,12:N0}");
            }

            return;
        }

        var field = FieldByReply.TryGetValue(typeName, out var name)
            ? typeof(SCPReplyMessage).GetField(name)
            : null;
        if (field?.GetValue(message) is not { } value)
        {
            Console.WriteLine("         (no decoder for this reply type in the probe; raw reply not printed)");
            return;
        }

        Dump(value, "         ", depth: 0);
    }

    private static void Dump(object value, string indent, int depth)
    {
        foreach (var field in value.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(field => field.MetadataToken))
        {
            var fieldValue = field.GetValue(value);
            switch (fieldValue)
            {
                case null:
                    Console.WriteLine($"{indent}{field.Name} = null");
                    break;
                case char[] chars:
                    Console.WriteLine($"{indent}{field.Name} = \"{new string(chars).TrimEnd('\0')}\"");
                    break;
                case byte[] bytes:
                    Console.WriteLine($"{indent}{field.Name} = {Convert.ToHexString(bytes.Take(64).ToArray())}{(bytes.Length > 64 ? "…" : "")} ({bytes.Length} bytes)");
                    break;
                case Array array:
                    var items = array.Cast<object?>().Take(40).Select(item => item is null ? "null" : IsSimple(item) ? item.ToString() : "{…}");
                    Console.WriteLine($"{indent}{field.Name}[{array.Length}] = {string.Join(" ", items)}{(array.Length > 40 ? " …" : "")}");
                    if (depth < 2 && array.Length > 0 && array.GetValue(0) is { } first && !IsSimple(first))
                    {
                        for (var i = 0; i < Math.Min(array.Length, 8); i++)
                        {
                            if (array.GetValue(i) is { } element)
                            {
                                Console.WriteLine($"{indent}  [{i}]");
                                Dump(element, indent + "    ", depth + 1);
                            }
                        }
                    }

                    break;
                case var simple when IsSimple(simple):
                    Console.WriteLine($"{indent}{field.Name} = {simple}");
                    break;
                default:
                    Console.WriteLine($"{indent}{field.Name}:");
                    if (depth < 3)
                    {
                        Dump(fieldValue, indent + "  ", depth + 1);
                    }

                    break;
            }
        }
    }

    private static bool IsSimple(object value) => value.GetType().IsPrimitive || value is string or decimal or Enum;
}

/// <summary>Writes to the console and the --out file at the same time.</summary>
internal sealed class TeeWriter(TextWriter first, TextWriter second) : TextWriter
{
    public override System.Text.Encoding Encoding => first.Encoding;

    public override void Write(char value)
    {
        first.Write(value);
        second.Write(value);
    }

    public override void Write(string? value)
    {
        first.Write(value);
        second.Write(value);
    }

    public override void WriteLine(string? value)
    {
        first.WriteLine(value);
        second.WriteLine(value);
    }
}
