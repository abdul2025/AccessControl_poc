using System.Globalization;
using AccessControl.Domain.Enums.Scps;
using AccessControl.Infrastructure.Aero.Commands;
using AccessControl.Infrastructure.Aero.Configuration;
using AccessControl.Infrastructure.Aero.Driver;
using AccessControl.Infrastructure.Aero.Messages;
using HID.Aero.ScpdNet.Wrapper;
using Microsoft.Extensions.Logging;

namespace AccessControl.Infrastructure.Aero.Provisioning;

/// <summary>One command of an apply run and how the controller answered; <see cref="Order"/> counts from 1 within the run.</summary>
public sealed record ApplyStepResult(int Order, AeroCommand Command, string Target, ScpCommandResult Result, int? Tag, string? Detail, DateTimeOffset AtUtc);

/// <summary>Stores each step as it happens, so the run log is complete even when the Gateway stops mid-run (keeps Aero DB-free).</summary>
public interface IApplyRecorder
{
    Task RecordAsync(ApplyStepResult step);
}

/// <summary>What to bring the controller to: a compiled version (configuration commands only) and its marker values.</summary>
public sealed record ApplyRequest(int Version, string CommandHash, IReadOnlyList<CompiledCommand> Configuration);

/// <summary>How the run ended; <see cref="FailedOrder"/> is the step that stopped it.</summary>
public sealed record ApplyResult(ScpApplyOutcome Outcome, int? FailedOrder, string? Reason);

/// <summary>
/// Brings one connected controller to a published version (docs/plans/step-4-publish-and-provisioning.md step 14;
/// spec §5.3, §3.7 rule 3; SDK §5.14). Commands go one at a time, each awaiting its command status:
/// <list type="number">
/// <item>1853 — the SIO / MP / CP / ACR allocations; fewer than 1107 allocates → Failed "re-initialize required".</item>
/// <item>1851 — the config marker; equal to (version, command hash) → UpToDate, nothing is sent.</item>
/// <item>The version's configuration commands in order; the first one not answered OK stops the run (Failed).</item>
/// <item>1852 allocate + write the new marker, 211 4 / 5 save host and card databases to flash.</item>
/// </list>
/// Verify is an optimisation: an unreadable allocation or marker leads to a full download, which is always safe. A lost
/// connection ends the run as Interrupted; the next connection starts again from verify. 303 is the caller's (once per session).
/// </summary>
public sealed partial class ConfigurationApplier(
    AeroCommandWriter writer,
    ControllerDataReplies dataReplies,
    TimeProvider timeProvider,
    ILogger<ConfigurationApplier> logger)
{
    /// <summary>How long a data reply (1851 / 1853) may follow its command status.</summary>
    private static readonly TimeSpan DataReplyTimeout = TimeSpan.FromSeconds(10);

    public async Task<ApplyResult> ApplyAsync(short scp, ApplyRequest request, IApplyRecorder recorder, CancellationToken sessionToken)
    {
        var run = new Run(scp, recorder, timeProvider);
        try
        {
            if (await CheckAllocationsAsync(run, sessionToken) is { } allocationFailure)
            {
                return allocationFailure;
            }

            var marker = await ReadMarkerAsync(run, sessionToken);
            if (marker is not null && marker.Matches(request.Version, request.CommandHash))
            {
                LogUpToDate(logger, scp, marker.ToString());
                return new ApplyResult(ScpApplyOutcome.UpToDate, null, $"The controller already holds version {request.Version} (config marker {marker}).");
            }

            LogDownloading(logger, scp, request.Version, request.Configuration.Count, marker?.ToString() ?? "none");
            foreach (var command in request.Configuration)
            {
                var outcome = await SendAsync(run, command.Command, command.Target, command.Payload, command.Text, sessionToken);
                if (!outcome.IsOk)
                {
                    return Stopped(run, outcome, $"{command.Command.Describe()} — {command.Target}: {outcome.Detail}");
                }
            }

            var newMarker = new ConfigMarker(request.Version, request.CommandHash);
            (AeroCommand Command, string Target, IConfigCommand? Payload, string Text)[] finish =
            [
                (AeroCommand.RemoteMemoryWrite, "Allocate the config marker area", null, ProvisioningCommands.MarkerAllocateText(scp)),
                (AeroCommand.RemoteMemoryWrite, $"Write the config marker {newMarker}", null, ProvisioningCommands.MarkerWriteText(scp, newMarker)),
                Flash(scp, ProvisioningCommands.SaveHostDatabase, "Save the host database to flash"),
                Flash(scp, ProvisioningCommands.SaveCardDatabase, "Save the card database to flash"),
            ];

            foreach (var (command, target, payload, text) in finish)
            {
                var outcome = await SendAsync(run, command, target, payload, text, sessionToken);
                if (!outcome.IsOk)
                {
                    // The configuration is on the controller but not marked (or not saved): the next connection downloads it again.
                    return Stopped(run, outcome, $"{target}: {outcome.Detail} The configuration was sent; it is downloaded again on the next connection.");
                }
            }

            return new ApplyResult(ScpApplyOutcome.Succeeded, null, null);
        }
        catch (OperationCanceledException) when (sessionToken.IsCancellationRequested)
        {
            return new ApplyResult(ScpApplyOutcome.Interrupted, null, "The connection to the controller ended during the run.");
        }
    }

    private static (AeroCommand, string, IConfigCommand?, string) Flash(short scp, short database, string target)
    {
        var payload = ProvisioningCommands.SaveToFlash(scp, database);
        return (AeroCommand.DualPortControl, target, payload, AeroCommandText.Format(AeroCommand.DualPortControl, payload));
    }

    private static ApplyResult Stopped(Run run, CommandOutcome outcome, string reason) => outcome.ConnectionLost
        ? new ApplyResult(ScpApplyOutcome.Interrupted, run.Order, "The connection to the controller ended during the run.")
        : new ApplyResult(ScpApplyOutcome.Failed, run.Order, reason);

    /// <returns>A Failed result when the controller allocates fewer objects than the configuration may address.</returns>
    private async Task<ApplyResult?> CheckAllocationsAsync(Run run, CancellationToken cancellationToken)
    {
        var payload = ProvisioningCommands.StructureStatusRequest(run.Scp);
        using var expectation = dataReplies.Expect<StructureStatusReply>(run.Scp);
        var (outcome, reply) = await SendForDataAsync(run, AeroCommand.StructureStatusRequest, payload, expectation, cancellationToken);
        if (outcome.ConnectionLost)
        {
            throw new OperationCanceledException(cancellationToken);
        }

        if (reply is null)
        {
            await run.RecordAsync(AeroCommand.StructureStatusRequest, "Read the allocations", outcome,
                outcome.IsOk ? "No structure status reply — allocation not checked." : $"{outcome.Detail} — allocation not checked.");
            return null;
        }

        var reported = reply.Structures.ToDictionary(structure => structure.StructureType);
        var lines = new List<string>();
        var shortfalls = new List<string>();
        foreach (var (type, name, allocated) in ProvisioningCommands.CheckedAllocations)
        {
            if (!reported.TryGetValue(type, out var structure))
            {
                lines.Add($"{name} not reported");
                continue;
            }

            lines.Add(string.Create(CultureInfo.InvariantCulture, $"{name} {structure.Records}"));
            if (structure.Records < allocated)
            {
                shortfalls.Add(string.Create(CultureInfo.InvariantCulture, $"{name} {structure.Records} (1107 allocates {allocated})"));
            }
        }

        await run.RecordAsync(AeroCommand.StructureStatusRequest, "Read the allocations", outcome, string.Join(", ", lines));
        if (shortfalls.Count == 0)
        {
            return null;
        }

        LogAllocationShort(logger, run.Scp, string.Join(", ", shortfalls));
        return new ApplyResult(ScpApplyOutcome.Failed, run.Order,
            $"Re-initialize required: the controller's memory layout differs from 1107 ({string.Join(", ", shortfalls)}). Nothing was downloaded.");
    }

    private async Task<ConfigMarker?> ReadMarkerAsync(Run run, CancellationToken cancellationToken)
    {
        using var expectation = dataReplies.Expect<MemoryReadReply>(run.Scp);
        var (outcome, reply) = await SendForDataAsync(run, AeroCommand.MemoryRead, ProvisioningCommands.MarkerRead(run.Scp), expectation, cancellationToken);
        if (outcome.ConnectionLost)
        {
            throw new OperationCanceledException(cancellationToken);
        }

        var marker = reply is null ? null : ConfigMarker.TryRead(reply.Base, reply.Data);
        var detail = marker is not null
            ? $"Config marker {marker}."
            : reply is not null
                ? "No config marker stored — full download."
                : $"{(outcome.IsOk ? "No memory read reply" : outcome.Detail)} — treated as no marker: full download.";
        await run.RecordAsync(AeroCommand.MemoryRead, "Read the config marker", outcome, detail);
        return marker;
    }

    private async Task<(CommandOutcome Outcome, TReply? Reply)> SendForDataAsync<TReply>(
        Run run,
        AeroCommand command,
        IConfigCommand payload,
        ControllerDataReplies.Expectation<TReply> expectation,
        CancellationToken cancellationToken) where TReply : AeroReply
    {
        var outcome = await writer.SendAsync(run.Scp, command, payload).WaitAsync(cancellationToken);
        var reply = outcome.IsOk ? await expectation.WaitAsync(DataReplyTimeout, cancellationToken) : null;
        return (outcome, reply);
    }

    private async Task<CommandOutcome> SendAsync(Run run, AeroCommand command, string target, IConfigCommand? payload, string text,
        CancellationToken cancellationToken)
    {
        var sending = payload is null ? writer.SendTextAsync(run.Scp, command, text) : writer.SendAsync(run.Scp, command, payload);
        var outcome = await sending.WaitAsync(cancellationToken);
        await run.RecordAsync(command, target, outcome, outcome.IsOk ? null : outcome.Detail);
        if (!outcome.IsOk)
        {
            LogCommandFailed(logger, run.Scp, command.Describe(), target, outcome.Detail);
        }

        return outcome;
    }

    /// <summary>Numbers the steps of one run and hands them to the recorder.</summary>
    private sealed class Run(short scp, IApplyRecorder recorder, TimeProvider timeProvider)
    {
        public short Scp { get; } = scp;

        public int Order { get; private set; }

        public Task RecordAsync(AeroCommand command, string target, CommandOutcome outcome, string? detail) =>
            recorder.RecordAsync(new ApplyStepResult(++Order, command, target, outcome.Result, outcome.Tag, detail, timeProvider.GetUtcNow()));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {ScpNumber}: config marker {Marker} matches — nothing to download.")]
    private static partial void LogUpToDate(ILogger logger, int scpNumber, string marker);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCP {ScpNumber}: downloading version {Version} ({Count} commands); marker on the controller: {Marker}.")]
    private static partial void LogDownloading(ILogger logger, int scpNumber, int version, int count, string marker);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SCP {ScpNumber}: {Command} ({Target}) not OK — {Detail}")]
    private static partial void LogCommandFailed(ILogger logger, int scpNumber, string command, string target, string detail);

    [LoggerMessage(Level = LogLevel.Error, Message = "SCP {ScpNumber}: allocation below 1107 ({Details}) — re-initialize required.")]
    private static partial void LogAllocationShort(ILogger logger, int scpNumber, string details);
}
