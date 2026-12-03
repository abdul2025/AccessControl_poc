using System.Collections.Concurrent;
using AccessControl.Domain.Enums.Scps;
using AccessControl.Infrastructure.Aero.Commands;
using AccessControl.Infrastructure.Aero.Messages;

namespace AccessControl.Infrastructure.Aero.Driver;

/// <summary>A command posted to a controller and still waiting for its command status reply.</summary>
public sealed record PendingCommand(int ScpNumber, int Tag, AeroCommand Command, DateTimeOffset PostedAtUtc);

/// <summary>
/// How a posted command ended (docs/plans/step-4-publish-and-provisioning.md step 13). <see cref="ConnectionLost"/>
/// means the session ended before the controller answered: the command may or may not have been applied.
/// </summary>
public sealed record CommandOutcome(ScpCommandResult Result, int? Tag, string Detail, bool ConnectionLost = false)
{
    public bool IsOk => Result == ScpCommandResult.Ok;
}

/// <summary>
/// Matches command status replies (by SCP and tag) to the commands that were posted, and completes the task each
/// caller may await. The reply loop only completes tasks; continuations run asynchronously, so a caller awaiting a
/// command can never block the loop.
/// </summary>
public sealed class PendingCommandRegistry
{
    /// <summary>How long a status reply that arrived before its command was registered is kept.</summary>
    private static readonly TimeSpan EarlyReplyLifetime = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<(int ScpNumber, int Tag), Entry> _pending = new();

    /// <summary>Status replies whose tag was not registered yet (the driver answers asynchronously) or never will be.</summary>
    private readonly ConcurrentDictionary<(int ScpNumber, int Tag), CommandStatusReply> _early = new();

    /// <returns>Completes with the command's status, <see cref="ScpCommandResult.NoReply"/> on timeout, or a lost connection.</returns>
    public Task<CommandOutcome> Register(PendingCommand command)
    {
        var key = (command.ScpNumber, command.Tag);
        var entry = new Entry(command, new TaskCompletionSource<CommandOutcome>(TaskCreationOptions.RunContinuationsAsynchronously));
        _pending[key] = entry;

        // A status that came in before this point was parked: apply it now (whoever removes the entry completes it).
        if (_early.TryRemove(key, out var early) && _pending.TryRemove(key, out var parked))
        {
            parked.Completion.TrySetResult(Outcome(early));
        }

        return entry.Completion.Task;
    }

    /// <returns>The posted command, or <c>null</c> when the tag is unknown (posted by another tool, or not registered yet).</returns>
    public PendingCommand? Complete(CommandStatusReply reply)
    {
        var key = (reply.ScpNumber, reply.Tag);
        if (_pending.TryRemove(key, out var entry))
        {
            entry.Completion.TrySetResult(Outcome(reply));
            return entry.Command;
        }

        _early[key] = reply;
        return null;
    }

    /// <summary>Removes and returns commands that received no status within <paramref name="timeout"/>.</summary>
    public IReadOnlyList<PendingCommand> RemoveExpired(DateTimeOffset nowUtc, TimeSpan timeout)
    {
        List<PendingCommand> expired = [];
        foreach (var (key, entry) in _pending)
        {
            if (nowUtc - entry.Command.PostedAtUtc >= timeout && _pending.TryRemove(key, out var removed))
            {
                removed.Completion.TrySetResult(new CommandOutcome(ScpCommandResult.NoReply, key.Tag,
                    $"No command status within {timeout.TotalSeconds:F0} s."));
                expired.Add(removed.Command);
            }
        }

        foreach (var (key, reply) in _early)
        {
            if (nowUtc - reply.ReceivedAtUtc >= EarlyReplyLifetime)
            {
                _early.TryRemove(key, out _);
            }
        }

        return expired;
    }

    /// <summary>The session ended: every command still waiting for this SCP ends as unanswered (connection lost).</summary>
    public void FailAll(int scpNumber)
    {
        foreach (var (key, _) in _pending)
        {
            if (key.ScpNumber == scpNumber && _pending.TryRemove(key, out var removed))
            {
                removed.Completion.TrySetResult(new CommandOutcome(ScpCommandResult.NoReply, key.Tag,
                    "The connection was lost before the controller answered.", ConnectionLost: true));
            }
        }
    }

    private static CommandOutcome Outcome(CommandStatusReply reply) =>
        new(reply.IsOk ? ScpCommandResult.Ok : ScpCommandResult.Nak, reply.Tag, reply.Describe());

    private sealed record Entry(PendingCommand Command, TaskCompletionSource<CommandOutcome> Completion);
}
