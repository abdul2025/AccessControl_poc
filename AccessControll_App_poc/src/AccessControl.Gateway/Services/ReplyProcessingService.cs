using AccessControl.Infrastructure.Aero;
using AccessControl.Infrastructure.Aero.Commands;
using AccessControl.Infrastructure.Aero.Driver;
using AccessControl.Infrastructure.Aero.Messages;
using AccessControl.Infrastructure.Aero.Provisioning;
using AccessControl.Infrastructure.Aero.Sessions;
using Microsoft.Extensions.Options;

namespace AccessControl.Gateway.Services;

/// <summary>
/// Consumes driver replies: tracks controller sessions, accepts connections, matches command statuses to
/// posted commands, logs every reply as structured data and hands every reply to <see cref="ActivityRecorder"/>, which
/// stores it in the controller activity log (docs/plans/step-9a-part1-controller-activity-log.md).
/// </summary>
internal sealed partial class ReplyProcessingService(
    AeroMessagePump pump,
    ControllerSessionTracker sessions,
    ControllerProvisioningService provisioning,
    HardwareStatusService hardwareStatus,
    CardReadRecorder cardReads,
    ActivityRecorder activity,
    CommandDispatchService commandDispatch,
    ConfigurationApplyService configurationApply,
    PendingCommandRegistry pendingCommands,
    ControllerDataReplies dataReplies,
    IOptions<AeroOptions> options,
    TimeProvider timeProvider,
    ILogger<ReplyProcessingService> logger) : BackgroundService
{
    private static readonly TimeSpan TimeoutSweepInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var sweep = SweepUnansweredCommandsAsync(stoppingToken);

        try
        {
            await foreach (var reply in pump.Replies.ReadAllAsync(stoppingToken))
            {
                Handle(reply);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host is stopping.
        }

        await sweep;
    }

    private void Handle(AeroReply reply)
    {
        switch (reply)
        {
            case CommStatusReply status:
                var newSession = sessions.OnCommStatus(status);
                LogCommStatus(logger, status.ScpNumber, status.ChannelId, AeroCodes.CommStatus(status.Status),
                    AeroCodes.CommError(status.ErrorCode), status.PreviousPrimaryComm, status.CurrentPrimaryComm, newSession);
                activity.OnCommStatus(status, newSession);
                if (!status.IsOnline)
                {
                    activity.OnConnectionLost(status.ScpNumber);
                    // Cancel the apply run first, then end its waiting command, so the run ends as Interrupted.
                    configurationApply.OnConnectionLost(status.ScpNumber);
                    pendingCommands.FailAll(status.ScpNumber);
                    provisioning.OnConnectionLost(status.ScpNumber);
                    provisioning.OnNoAnswer(status.ScpNumber, $"{AeroCodes.CommStatus(status.Status)} ({AeroCodes.CommError(status.ErrorCode)})");
                    hardwareStatus.OnConnectionLost(status.ScpNumber);
                    commandDispatch.OnConnectionLost(status.ScpNumber);
                }

                break;

            case IdReportReply report:
                var clockOffset = report.ControllerClockUtc - report.ReceivedAtUtc;
                LogIdReport(logger, report.ScpNumber, report.SerialNumber, report.DeviceId, report.DeviceVersion,
                    report.FirmwareVersion, report.MacAddress, report.ProgrammedScpId, report.CardsStored, report.CardCapacity,
                    report.DipSwitchesCurrent, report.TlsStatus, report.FirmwareAdvisory, clockOffset.TotalSeconds);
                activity.OnIdReport(report);
                // Once per connection: the driver may repeat the ID report while the controller connects.
                if (sessions.TryBeginAcceptance(report.ScpNumber))
                {
                    provisioning.OnIdReport(report);
                }

                break;

            case CommandStatusReply commandStatus:
                var posted = pendingCommands.Complete(commandStatus);
                var commandName = posted?.Command.Describe() ?? "(not posted by the Gateway)";
                activity.OnCommandStatus(commandStatus, posted?.Command.Describe());
                if (commandStatus.IsOk)
                {
                    LogCommandOk(logger, commandStatus.ScpNumber, commandName, commandStatus.Tag);
                }
                else
                {
                    LogCommandNotOk(logger, commandStatus.ScpNumber, commandName, commandStatus.Tag, commandStatus.Describe());
                }

                commandDispatch.OnCommandStatus(commandStatus);
                break;

            case NakReply nak:
                LogNak(logger, nak.ScpNumber, AeroCodes.NakReason(nak.Reason), nak.Reason, nak.DescriptionCode, nak.Data, nak.CommandBytes);
                activity.OnNak(nak);
                break;

            case TransactionReply transaction:
                LogTransaction(logger, transaction.ScpNumber, transaction.SerialNumber, transaction.TransactionType,
                    transaction.TransactionCode, transaction.SourceType, transaction.SourceNumber, transaction.OccurredAtUtc);
                activity.OnTransaction(transaction);
                hardwareStatus.OnTransaction(transaction);
                cardReads.OnTransaction(transaction);
                break;

            case MemoryReadReply memoryRead:
                LogMemoryRead(logger, memoryRead.ScpNumber, memoryRead.Base, memoryRead.Size, Convert.ToHexString(memoryRead.Data));
                activity.OnMemoryRead(memoryRead);
                dataReplies.Deliver(memoryRead);
                break;

            case StructureStatusReply structureStatus:
                LogStructureStatus(logger, structureStatus.ScpNumber, string.Join(", ", structureStatus.Structures.Select(structure =>
                    $"type {structure.StructureType}: {structure.Records} records x {structure.RecordSize} B, {structure.Active} active")));
                activity.OnStructureStatus(structureStatus);
                dataReplies.Deliver(structureStatus);
                break;

            case TransactionLogStatusReply logStatus:
                LogTransactionLogStatus(logger, logStatus.ScpNumber, logStatus.Oldest, logStatus.LastReported, logStatus.LastLogged,
                    logStatus.Capacity, logStatus.ReportingDisabled);
                activity.OnTransactionLogStatus(logStatus);
                break;

            case SioStatusReply sioStatus:
                activity.OnSioStatus(sioStatus);
                hardwareStatus.OnSioStatus(sioStatus);
                break;

            case AcrStatusReply acrStatus:
                activity.OnAcrStatus(acrStatus);
                hardwareStatus.OnAcrStatus(acrStatus);
                break;

            case OtherReply other:
                LogOtherReply(logger, other.ScpNumber, other.ReplyType);
                activity.OnOtherReply(other);
                break;
        }
    }

    private async Task SweepUnansweredCommandsAsync(CancellationToken stoppingToken)
    {
        var timeout = TimeSpan.FromSeconds(options.Value.CommandStatusTimeoutSeconds);
        using var timer = new PeriodicTimer(TimeoutSweepInterval, timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                foreach (var command in pendingCommands.RemoveExpired(timeProvider.GetUtcNow(), timeout))
                {
                    LogCommandUnanswered(logger, command.ScpNumber, command.Command.Describe(), command.Tag, timeout.TotalSeconds);
                    activity.OnCommandUnanswered(command.ScpNumber, command.Command.Describe(), command.Tag, timeout.TotalSeconds);
                    commandDispatch.OnCommandUnanswered(command.ScpNumber, command.Tag);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host is stopping.
        }
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "SCP {ScpNumber} comm status: {Status} ({Error}), channel {ChannelId}, primary {PreviousPrimary} -> {CurrentPrimary}, new session {NewSession}.")]
    private static partial void LogCommStatus(ILogger logger, int scpNumber, int channelId, string status, string error,
        int previousPrimary, int currentPrimary, bool newSession);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "SCP {ScpNumber} ID report: serial {SerialNumber}, device {DeviceId} v{DeviceVersion}, firmware {Firmware}, MAC {Mac}, programmed SCP ID {ProgrammedScpId}, cards {CardsStored}/{CardCapacity}, DIP {DipSwitches}, TLS {TlsStatus}, firmware advisory {FirmwareAdvisory}, clock offset {ClockOffsetSeconds:F0}s.")]
    private static partial void LogIdReport(ILogger logger, int scpNumber, int serialNumber, int deviceId, int deviceVersion,
        string firmware, string mac, int programmedScpId, int cardsStored, int cardCapacity, int dipSwitches, int tlsStatus,
        int firmwareAdvisory, double clockOffsetSeconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {ScpNumber}: {Command} (tag {Tag}) OK.")]
    private static partial void LogCommandOk(ILogger logger, int scpNumber, string command, int tag);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SCP {ScpNumber}: {Command} (tag {Tag}) {Status}.")]
    private static partial void LogCommandNotOk(ILogger logger, int scpNumber, string command, int tag, string status);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "SCP {ScpNumber} NAK: {Reason} (reason {ReasonCode}, description {DescriptionCode}, data {Data}), command bytes {CommandBytes}.")]
    private static partial void LogNak(ILogger logger, int scpNumber, string reason, int reasonCode, int descriptionCode, int data, string commandBytes);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "SCP {ScpNumber} transaction #{SerialNumber} [{TransactionType}:{TransactionCode}] source {SourceType}-{SourceNumber} at {OccurredAtUtc:u}.")]
    private static partial void LogTransaction(ILogger logger, int scpNumber, int serialNumber, int transactionType,
        int transactionCode, int sourceType, int sourceNumber, DateTimeOffset occurredAtUtc);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "SCP {ScpNumber} transaction log: oldest #{Oldest}, last reported #{LastReported}, last logged #{LastLogged}, capacity {Capacity}, reporting disabled {ReportingDisabled}.")]
    private static partial void LogTransactionLogStatus(ILogger logger, int scpNumber, int oldest, int lastReported, int lastLogged,
        int capacity, bool reportingDisabled);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {ScpNumber} memory read (1851): offset {Offset}, {Size} bytes {Data}.")]
    private static partial void LogMemoryRead(ILogger logger, int scpNumber, int offset, int size, string data);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {ScpNumber} structure status (1853): {Structures}.")]
    private static partial void LogStructureStatus(ILogger logger, int scpNumber, string structures);

    [LoggerMessage(Level = LogLevel.Debug, Message = "SCP {ScpNumber}: reply type {ReplyType} received (not interpreted yet).")]
    private static partial void LogOtherReply(ILogger logger, int scpNumber, int replyType);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SCP {ScpNumber}: {Command} (tag {Tag}) received no command status within {TimeoutSeconds}s.")]
    private static partial void LogCommandUnanswered(ILogger logger, int scpNumber, string command, int tag, double timeoutSeconds);
}
