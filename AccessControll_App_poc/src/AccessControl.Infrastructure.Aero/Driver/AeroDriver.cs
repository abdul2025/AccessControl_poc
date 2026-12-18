using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Domain.Catalog;
using AccessControl.Infrastructure.Aero.Commands;
using HID.Aero.ScpdNet.Wrapper;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AccessControl.Infrastructure.Aero.Driver;

/// <summary>
/// Owns the driver's process-wide lifetime: command 11 (allocate) and 19 on start, 12 (IP Client listener) once the
/// IP Server controllers exist, command 203 (shutdown) on stop (spec §5.3, §5.0 rule 5). Exactly one instance per process.
/// The 11 / 19 / 12 values come from <see cref="DriverStartSettings"/> and are fixed for the run (<see cref="Current"/>);
/// the rest (debug file) from <see cref="AeroOptions"/>.
/// </summary>
public sealed partial class AeroDriver(IOptions<AeroOptions> options, TimeProvider timeProvider, ILogger<AeroDriver> logger)
{
    private readonly Lock _gate = new();
    private bool _started;

    /// <summary>The driver's API version (e.g. 4.7.1.41) once started; <c>null</c> before.</summary>
    public string? DriverVersion { get; private set; }

    /// <summary>The SDK package and the driver / wrapper files this process loaded; <c>null</c> before start.</summary>
    public DriverSdkDto? Sdk { get; private set; }

    /// <summary>When commands 11 and 19 were accepted; <c>null</c> while the driver is not started.</summary>
    public DateTimeOffset? StartedAtUtc { get; private set; }

    /// <summary>The IP Client listener (12) is open.</summary>
    public bool IsListening { get; private set; }

    /// <summary>True between <see cref="Start"/> and <see cref="Stop"/>.</summary>
    public bool IsStarted
    {
        get
        {
            lock (_gate)
            {
                return _started;
            }
        }
    }

    /// <summary>Full path of HID's driver debug file (<see cref="AeroOptions.DebugFilePath"/>); <c>null</c> when it is off.</summary>
    public string? DebugFile { get; private set; }

    /// <summary>
    /// A relative path is taken from the Gateway's folder, not the working directory: a Windows service runs in
    /// System32, and the native driver would write there. The folder is created; the driver appends to the file (SDK
    /// driver debug functions), so it is meant for development and the sandbox only.
    /// </summary>
    private static string ResolveDebugFile(string configuredPath)
    {
        var path = Path.IsPathRooted(configuredPath) ? configuredPath : Path.Combine(AppContext.BaseDirectory, configuredPath);
        var fullPath = Path.GetFullPath(path);
        if (Path.GetDirectoryName(fullPath) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
        }

        return fullPath;
    }

    /// <summary>The 11 / 19 / 12 values of this driver run; <c>null</c> while the driver is not started.</summary>
    public DriverStartSettings? Current { get; private set; }

    /// <summary>
    /// The 11 / 19 / 12 values of this driver run. Only valid while the driver is started: everything that numbers
    /// channels or SCPs must use these.
    /// </summary>
    public DriverCommandValues Values =>
        Current?.Values ?? throw new InvalidOperationException("The HID Aero driver is not started.");

    /// <summary>Loads the driver and sends 11 and 19 with <paramref name="start"/>'s values (once per driver start).</summary>
    public void Start(DriverStartSettings start)
    {
        lock (_gate)
        {
            if (_started)
            {
                return;
            }

            if (start.Values.Validate() is { } invalid)
            {
                throw new InvalidOperationException($"The driver settings v{start.Version} are invalid: {invalid}");
            }

            var settings = options.Value;
            var values = start.Values;
            var fileVersion = NativeDriverGuard.EnsureLoadable();
            var version = SCPDLL.scpGetDllVersion();
            LogDriverLoaded(logger, fileVersion, FormatPackedVersion(version));
            Sdk = AeroSdkInfo.Read();

            if (!string.IsNullOrWhiteSpace(settings.DebugFilePath))
            {
                var debugFile = ResolveDebugFile(settings.DebugFilePath);
                SCPDLL.scpDebugSetFile((int)enSCPDebugLevel.enSCPDebugToFile, debugFile);
                DebugFile = debugFile;
                LogDebugFileEnabled(logger, debugFile);
            }

            Post(AeroCommand.SystemLevelSpecification, new CC_SYS
            {
                nPorts = (short)values.MaxChannels,
                nScps = (short)values.MaxControllers,
                nTimezones = DriverCommandFixedValues.Timezones,
                nHolidays = DriverCommandFixedValues.Holidays,
                bDirectMode = DriverCommandFixedValues.DirectMode,
                debug_rq = DriverCommandFixedValues.DebugRequest,
            });

            // Once per driver start, before any controller can call in (SDK §14.11; spec §5.0 rule 4): the controller's
            // stored ID is used when free, otherwise one from this range — never a record's number.
            Post(AeroCommand.IpClientIdAssignment, new CC_IP_CLIENT_ID_ASSIGN
            {
                assignmentFlags = (short)values.AssignmentFlags,  // decrement / no re-use; never "No Hw ID" (spec open item 16)
                lowScpID = (short)values.IpClientIdRangeLow,
                highScpID = (short)values.IpClientIdRangeHigh,
            });

            LogStartValues(logger, start.Version, values.MaxChannels, values.MaxControllers, values.AssignmentFlags, values.IpClientIdRangeLow, values.IpClientIdRangeHigh);
            Current = start;
            _started = true;
            DriverVersion = FormatPackedVersion(version);
            StartedAtUtc = timeProvider.GetUtcNow();
        }
    }

    /// <summary>
    /// Command 12 for the IP Client listener. Called after the IP Server controllers were created (1013), so their SCP
    /// numbers are reserved before any controller can call in (spec §5.0 rule 5; step 4e).
    /// </summary>
    public void OpenIpClientListener()
    {
        lock (_gate)
        {
            if (!_started)
            {
                throw new InvalidOperationException("The HID Aero driver is not started.");
            }

            if (IsListening)
            {
                return;
            }

            var settings = Values;
            Post(AeroCommand.CreateChannel, new CC_CHANNEL
            {
                nChannelId = (short)settings.ChannelId,
                cType = (short)settings.ChannelType,
                cPort = (short)settings.Port,
                baud_rate = DriverCommandFixedValues.BaudRate,
                timer1 = settings.ReplyTimeoutMilliseconds,
                timer2 = settings.RetryIntervalMilliseconds,
                cModemId = null!,   // not used for TCP/IP; the HID samples pass null as well
                cRTSMode = DriverCommandFixedValues.RtsMode,
            });

            IsListening = true;
            LogListening(logger, settings.Port, settings.ChannelId, settings.ChannelType, settings.IpClientIdRangeLow, settings.IpClientIdRangeHigh);
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (!_started)
            {
                return;
            }

            // 203's structure (CC_SCP_DOWN, SDK §3.5) is not in wrapper 4.7.1.32 (SDK package 4.7.1.41), so this is the one string command.
            // The trailing 0 is the SDK's dummy argument: a text command without an argument is discarded (§3.5.1);
            // HID's AeroChat sends "203 0" too.
            var accepted = SCPDLL.scpConfigCommand($"{(short)AeroCommand.Shutdown} 0");
            _started = false;
            IsListening = false;
            StartedAtUtc = null;
            Current = null;
            LogShutdown(logger, accepted);
        }
    }

    /// <summary>Driver-level command (11, 12, 19, 1013, 207 …): the driver answers by accepting it or not.</summary>
    internal static void Post(AeroCommand command, IConfigCommand payload)
    {
        if (!new SCPConfig().scpCfgCmndEx((short)command, payload))
        {
            throw new InvalidOperationException(
                $"The HID Aero driver rejected command {command.Describe()} (post error {SCPDLL.scpGetPostError()}).");
        }
    }

    /// <summary>The driver packs its version one byte per part: 0x04070129 = 4.7.1.41.</summary>
    private static string FormatPackedVersion(int version) =>
        $"{(version >> 24) & 0xFF}.{(version >> 16) & 0xFF}.{(version >> 8) & 0xFF}.{version & 0xFF}";

    [LoggerMessage(Level = LogLevel.Information, Message = "HID Aero driver loaded: file {FileVersion}, API {ApiVersion}.")]
    private static partial void LogDriverLoaded(ILogger logger, string fileVersion, string apiVersion);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Commands 11 and 19 accepted (saved settings v{Version}): {MaxChannels} channels, {MaxControllers} controllers, assignment flags {AssignmentFlags}, IP Client SCP IDs {RangeLow}-{RangeHigh}.")]
    private static partial void LogStartValues(ILogger logger, int version, int maxChannels, int maxControllers, int assignmentFlags, int rangeLow, int rangeHigh);

    [LoggerMessage(Level = LogLevel.Information, Message = "HID Aero driver debug file enabled: {Path}.")]
    private static partial void LogDebugFileEnabled(ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Command 12 accepted. Listening for IP Client controllers on TCP {Port}, channel {ChannelId}, cType {ChannelType}; fallback SCP IDs {RangeLow}-{RangeHigh}.")]
    private static partial void LogListening(ILogger logger, int port, int channelId, int channelType, int rangeLow, int rangeHigh);

    [LoggerMessage(Level = LogLevel.Information, Message = "Command 203 Shutdown sent (accepted: {Accepted}). Driver channels closed.")]
    private static partial void LogShutdown(ILogger logger, bool accepted);
}
