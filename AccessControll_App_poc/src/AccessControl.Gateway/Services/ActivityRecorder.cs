using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Threading.Channels;
using AccessControl.Application.Features.ControllerActivity.DTOs;
using AccessControl.Domain.Enums.ControllerActivity;
using AccessControl.Infrastructure.Aero.Messages;

namespace AccessControl.Gateway.Services;

/// <summary>One item of the activity queue: a transaction or a driver message.</summary>
internal sealed record ActivityEntry(ControllerTransactionDto? Transaction, DriverMessageDto? Message);

/// <summary>
/// Turns every driver reply — and what the Gateway itself notes about the driver and its controllers — into a row of
/// the controller activity log (docs/plans/step-9a-part1-controller-activity-log.md). Rows are queued here and written by
/// <see cref="ActivityWriterService"/>, so the reply loop never waits for SQL (spec §3.5 rule 3). Each row is stamped
/// with its controller record when it is <b>queued</b>, so a disconnect before the write cannot lose the attribution.
/// </summary>
internal sealed partial class ActivityRecorder(TimeProvider timeProvider, ILogger<ActivityRecorder> logger)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private readonly Channel<ActivityEntry> _queue = Channel.CreateUnbounded<ActivityEntry>(new UnboundedChannelOptions { SingleReader = true });

    /// <summary>Accepted controllers by driver SCP ID (set at acceptance, which always precedes 303 and so every transaction).</summary>
    private readonly ConcurrentDictionary<int, AcceptedController> _controllers = new();

    /// <summary>Last transaction serial per controller record, to notice skipped serials.</summary>
    private readonly ConcurrentDictionary<Guid, int> _lastSerials = new();

    public ChannelReader<ActivityEntry> Reader => _queue.Reader;

    /// <summary>
    /// IP Server controllers by SCP number (= driver ID, chosen by the Gateway in 1013): their rows are attributed from
    /// the first connection attempt on, offline included, until the connection is removed (step 4e).
    /// </summary>
    private readonly ConcurrentDictionary<int, AcceptedController> _ipServers = new();

    public void OnAccepted(int driverScpId, Guid scpId, short scpNumber) => _controllers[driverScpId] = new AcceptedController(scpId, scpNumber);

    public void OnIpServerConnected(short scpNumber, Guid scpId) => _ipServers[scpNumber] = new AcceptedController(scpId, scpNumber);

    public void OnIpServerRemoved(short scpNumber) => _ipServers.TryRemove(scpNumber, out _);

    /// <summary>After the connection-lost row has been queued: the driver SCP ID may be given to another controller next.</summary>
    public void OnConnectionLost(int driverScpId) => _controllers.TryRemove(driverScpId, out _);

    // ── Driver replies ──────────────────────────────────────────────────────────────────────────────────────────────

    public void OnTransaction(TransactionReply reply)
    {
        var scpId = ScpIdOf(reply.ScpNumber);
        Enqueue(new ActivityEntry(
            new ControllerTransactionDto(
                scpId,
                reply.ScpNumber,
                reply.SerialNumber,
                reply.OccurredAtUtc,
                reply.ReceivedAtUtc,
                (short)reply.SourceType,
                (short)reply.SourceNumber,
                (short)reply.TransactionType,
                reply.TransactionTypeName,
                (short)reply.TransactionCode,
                reply.DetailJson),
            null));

        if (scpId is { } id)
        {
            CheckSerialGap(reply, id);
        }
    }

    public void OnCommStatus(CommStatusReply reply, bool newSession) => Message(
        reply,
        DriverMessageKind.Connection,
        isProblem: !reply.IsOnline,
        $"{(reply.IsOnline ? "Online" : "Offline")} — {AeroCodes.CommStatus(reply.Status)} ({AeroCodes.CommError(reply.ErrorCode)}), channel {reply.ChannelId}{(newSession ? ", new session" : "")}.",
        new
        {
            reply.ChannelId,
            reply.Status,
            StatusText = AeroCodes.CommStatus(reply.Status),
            reply.ErrorCode,
            ErrorText = AeroCodes.CommError(reply.ErrorCode),
            reply.PreviousPrimaryComm,
            reply.CurrentPrimaryComm,
            NewSession = newSession,
        });

    public void OnIdReport(IdReportReply reply)
    {
        var clockOffset = (reply.ControllerClockUtc - reply.ReceivedAtUtc).TotalSeconds;
        Message(
            reply,
            DriverMessageKind.IdReport,
            isProblem: false,
            string.Create(CultureInfo.InvariantCulture,
                $"ID report: serial {reply.SerialNumber}, {AeroCodes.DeviceName(reply.DeviceId)}, firmware {reply.FirmwareVersion}, MAC {reply.MacAddress}, stored SCP ID {reply.ProgrammedScpId}, cards {reply.CardsStored}/{reply.CardCapacity}, TLS status {reply.TlsStatus}, DIP {reply.DipSwitchesCurrent}, clock offset {clockOffset:+0;-0;0} s."),
            new
            {
                reply.SerialNumber,
                reply.DeviceId,
                DeviceName = AeroCodes.DeviceName(reply.DeviceId),
                reply.DeviceVersion,
                reply.FirmwareVersion,
                reply.MacAddress,
                reply.ProgrammedScpId,
                reply.ControllerClockUtc,
                ClockOffsetSeconds = Math.Round(clockOffset, 1),
                reply.CardCapacity,
                reply.CardsStored,
                reply.DipSwitchesAtPowerUp,
                reply.DipSwitchesCurrent,
                reply.TlsStatus,
                reply.FirmwareAdvisory,
                reply.OemCode,
            });
    }

    /// <param name="command">The command it answers when the Gateway posted it ("1107 Device specification" …); null otherwise.</param>
    public void OnCommandStatus(CommandStatusReply reply, string? command) => Message(
        reply,
        DriverMessageKind.CommandStatus,
        isProblem: !reply.IsOk,
        $"{command ?? "Command not posted by this Gateway"} (tag {reply.Tag}): {reply.Describe()}.",
        new
        {
            Command = command,
            reply.Tag,
            reply.Status,
            StatusText = AeroCodes.CommandStatus(reply.Status),
            reply.NakReason,
            NakReasonText = reply.NakReason is { } reason ? AeroCodes.NakReason(reason) : null,
            reply.NakDescriptionCode,
        });

    public void OnNak(NakReply reply) => Message(
        reply,
        DriverMessageKind.Nak,
        isProblem: true,
        $"NAK: {AeroCodes.NakReason(reply.Reason)} (reason {reply.Reason}, description {reply.DescriptionCode}, data {reply.Data}).",
        new { reply.Reason, ReasonText = AeroCodes.NakReason(reply.Reason), reply.DescriptionCode, reply.Data, reply.CommandBytes });

    public void OnTransactionLogStatus(TransactionLogStatusReply reply) => Message(
        reply,
        DriverMessageKind.TransactionLogStatus,
        isProblem: false,
        $"Transaction log: oldest #{reply.Oldest}, last reported #{reply.LastReported}, last logged #{reply.LastLogged}, capacity {reply.Capacity}; reporting {(reply.ReportingDisabled ? "off (until 303)" : "on")}.",
        new { reply.Capacity, reply.Oldest, reply.LastReported, reply.LastLogged, reply.ReportingDisabled });

    public void OnSioStatus(SioStatusReply reply) => Message(
        reply,
        DriverMessageKind.StatusReply,
        isProblem: !reply.IsOnline,
        $"SIO {reply.SioNumber} status: {(reply.IsOnline ? "online" : "offline")} (communication status {reply.CommStatus}).",
        new
        {
            reply.SioNumber,
            reply.CommStatus,
            reply.CabinetTamperStatus,
            reply.PowerStatus,
            reply.InputStatus,
            reply.OutputStatus,
            reply.ReaderStatus,
        });

    public void OnAcrStatus(AcrStatusReply reply) => Message(
        reply,
        DriverMessageKind.StatusReply,
        isProblem: false,
        $"ACR {reply.AcrNumber} status: mode {reply.Mode}, door status {reply.DoorStatus}, access point status {reply.AccessPointStatus}.",
        new { reply.AcrNumber, reply.Mode, reply.ReaderStatus, reply.StrikeStatus, reply.DoorStatus, reply.AccessPointStatus });

    public void OnMemoryRead(MemoryReadReply reply) => Message(
        reply,
        DriverMessageKind.MemoryData,
        isProblem: false,
        $"Memory read (1851): type {reply.Type}, offset {reply.Base}, {reply.Size} bytes.",
        new { reply.Type, reply.Base, reply.Size, Data = Convert.ToHexString(reply.Data) });

    public void OnStructureStatus(StructureStatusReply reply) => Message(
        reply,
        DriverMessageKind.MemoryData,
        isProblem: false,
        $"Structure status (1853): {string.Join(", ", reply.Structures.Select(structure => $"type {structure.StructureType}: {structure.Records} records"))}.",
        new { reply.Structures });

    public void OnOtherReply(OtherReply reply)
    {
        var name = AeroCodes.ReplyTypeName(reply.ReplyType);
        Enqueue(new ActivityEntry(null, new DriverMessageDto(
            ScpIdOf(reply.ScpNumber),
            reply.ScpNumber,
            reply.ReceivedAtUtc,
            DriverMessageKind.Other,
            reply.ReplyType,
            name,
            IsProblem: false,
            $"Reply type {reply.ReplyType} ({name ?? "not in the wrapper"}){(reply.DetailJson is null ? " — no body decoded" : "")}.",
            reply.DetailJson)));
    }

    // ── The Gateway's own notes ─────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A decision about a controller that called in (accepted, available, rejected …).</summary>
    public void OnProvisioning(int driverScpId, Guid? scpId, string summary, bool isProblem, object? detail = null) =>
        Enqueue(new ActivityEntry(null, new DriverMessageDto(
            scpId ?? ScpIdOf(driverScpId), driverScpId, Now, DriverMessageKind.Provisioning, null, null, isProblem, summary, Serialize(detail))));

    public void OnCommandUnanswered(int driverScpId, string command, int tag, double timeoutSeconds) =>
        Enqueue(new ActivityEntry(null, new DriverMessageDto(
            ScpIdOf(driverScpId),
            driverScpId,
            Now,
            DriverMessageKind.CommandUnanswered,
            null,
            null,
            IsProblem: true,
            string.Create(CultureInfo.InvariantCulture, $"{command} (tag {tag}): no command status within {timeoutSeconds:0} s."),
            Serialize(new { Command = command, Tag = tag, TimeoutSeconds = timeoutSeconds }))));

    public void OnDriverLifecycle(string summary, bool isProblem, object? detail = null) =>
        Enqueue(new ActivityEntry(null, new DriverMessageDto(
            null, null, Now, DriverMessageKind.DriverLifecycle, null, null, isProblem, summary, Serialize(detail))));

    // ── Helpers ─────────────────────────────────────────────────────────────────────────────────────────────────────

    private DateTimeOffset Now => timeProvider.GetUtcNow();

    private Guid? ScpIdOf(int driverScpId) =>
        _controllers.TryGetValue(driverScpId, out var controller) || _ipServers.TryGetValue(driverScpId, out controller)
            ? controller.ScpId
            : null;

    private void Message(AeroReply reply, DriverMessageKind kind, bool isProblem, string summary, object detail)
    {
        var replyType = ReplyTypeOf(reply);
        Enqueue(new ActivityEntry(null, new DriverMessageDto(
            ScpIdOf(reply.ScpNumber),
            reply.ScpNumber,
            reply.ReceivedAtUtc,
            kind,
            replyType,
            replyType is { } type ? AeroCodes.ReplyTypeName(type) : null,
            isProblem,
            summary,
            Serialize(detail))));
    }

    /// <summary>HID reply type numbers (wrapper <c>enSCPReplyType</c>) of the replies the Gateway decodes.</summary>
    private static int? ReplyTypeOf(AeroReply reply) => reply switch
    {
        CommStatusReply => 2,
        NakReply => 3,
        IdReportReply => 4,
        TransactionLogStatusReply => 6,
        TransactionReply => 7,
        SioStatusReply => 9,
        AcrStatusReply => 12,
        CommandStatusReply => 15,
        StructureStatusReply => 20,
        MemoryReadReply => 1851,
        OtherReply other => other.ReplyType,
        _ => null,
    };

    /// <summary>
    /// Serials of one controller normally follow each other. A jump means transactions were not received (or were
    /// filtered by the controller): noted as a problem so it can be checked against the transaction log status
    /// (plan §8 risk 1). A lower serial (replay after 303, or a reset) is not a gap.
    /// </summary>
    private void CheckSerialGap(TransactionReply reply, Guid scpId)
    {
        var serial = reply.SerialNumber;
        if (_lastSerials.TryGetValue(scpId, out var last) && serial > last + 1)
        {
            var missing = serial - last - 1;
            LogSerialGap(logger, reply.ScpNumber, last, serial, missing);
            Enqueue(new ActivityEntry(null, new DriverMessageDto(
                scpId,
                reply.ScpNumber,
                reply.ReceivedAtUtc,
                DriverMessageKind.TransactionGap,
                null,
                null,
                IsProblem: true,
                $"Transaction serials #{last + 1}–#{serial - 1} not received ({missing}): #{last} was followed by #{serial}.",
                Serialize(new { LastSerial = last, NextSerial = serial, Missing = missing }))));
        }

        _lastSerials[scpId] = serial;
    }

    private void Enqueue(ActivityEntry entry)
    {
        // Unbounded: never blocks and never fails while the writer runs; after the writer completed the queue, it is logged.
        if (!_queue.Writer.TryWrite(entry))
        {
            LogQueueClosed(logger, entry.Transaction is not null ? "transaction" : entry.Message?.Kind.ToString() ?? "entry");
        }
    }

    private static string? Serialize(object? detail) => detail is null ? null : JsonSerializer.Serialize(detail, Json);

    private sealed record AcceptedController(Guid ScpId, short ScpNumber);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "SCP {DriverScpId}: transaction #{LastSerial} was followed by #{NextSerial} — {Missing} serial(s) not received.")]
    private static partial void LogSerialGap(ILogger logger, int driverScpId, int lastSerial, int nextSerial, int missing);

    [LoggerMessage(Level = LogLevel.Error, Message = "Activity log is closed (Gateway stopping): a {Entry} row was not stored.")]
    private static partial void LogQueueClosed(ILogger logger, string entry);

    /// <summary>Called by the writer once it has drained the queue at shutdown.</summary>
    public void Complete() => _queue.Writer.TryComplete();
}
