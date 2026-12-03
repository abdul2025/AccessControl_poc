using System.Collections.Concurrent;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Enums.Scps;
using AccessControl.Infrastructure.Aero.Commands;
using HID.Aero.ScpdNet.Wrapper;

namespace AccessControl.Infrastructure.Aero.Driver;

/// <summary>
/// Posts commands to a controller and records their tag so the command status reply can be matched. Every
/// controller-bound command must go through here: the wrapper has no "post with tag" call for structures, so the tag is
/// read with scpGetTagLastPosted while a per-SCP lock is held.
/// </summary>
public sealed class AeroCommandWriter(PendingCommandRegistry registry, TimeProvider timeProvider)
{
    public const string PostRejectedErrorCode = "Aero.PostRejected";

    private readonly ConcurrentDictionary<int, Lock> _scpLocks = new();

    /// <returns>The driver tag of the posted command, or a failure when the driver refused to queue it.</returns>
    public Result<int> Post(short scpNumber, AeroCommand command, IConfigCommand payload) =>
        PostCore(scpNumber, command, () => new SCPConfig().scpCfgCmndEx((short)command, payload)).Tag;

    /// <summary>Posts and completes when the controller answered (or did not in time, or the connection was lost).</summary>
    public Task<CommandOutcome> SendAsync(short scpNumber, AeroCommand command, IConfigCommand payload) =>
        Await(PostCore(scpNumber, command, () => new SCPConfig().scpCfgCmndEx((short)command, payload)));

    /// <summary>
    /// Posts a command in HID string form ("1852 3 0 0 40 41435001…") — for commands the wrapper has no structure for
    /// (1852). The text must start with <paramref name="command"/> and <paramref name="scpNumber"/>.
    /// </summary>
    public Task<CommandOutcome> SendTextAsync(short scpNumber, AeroCommand command, string text)
    {
        var prefix = $"{(short)command} {scpNumber} ";
        if (!text.StartsWith(prefix, StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{text}' is not a {command.Describe()} command for SCP {scpNumber}.", nameof(text));
        }

        return Await(PostCore(scpNumber, command, () => SCPDLL.scpConfigCommand(text)));
    }

    private (Result<int> Tag, Task<CommandOutcome>? Completion) PostCore(short scpNumber, AeroCommand command, Func<bool> post)
    {
        lock (_scpLocks.GetOrAdd(scpNumber, _ => new Lock()))
        {
            if (!post())
            {
                return (Result<int>.Failure(
                    PostRejectedErrorCode,
                    $"The driver did not queue {command.Describe()} for SCP {scpNumber} (post error {SCPDLL.scpGetPostError()})."), null);
            }

            var tag = SCPDLL.scpGetTagLastPosted(scpNumber);
            var completion = registry.Register(new PendingCommand(scpNumber, tag, command, timeProvider.GetUtcNow()));
            return (Result<int>.Success(tag), completion);
        }
    }

    private static Task<CommandOutcome> Await((Result<int> Tag, Task<CommandOutcome>? Completion) posted) =>
        posted.Completion ?? Task.FromResult(new CommandOutcome(ScpCommandResult.PostRejected, null, posted.Tag.ErrorMessage!));
}
