using System.Collections.Concurrent;
using AccessControl.Infrastructure.Aero.Messages;

namespace AccessControl.Infrastructure.Aero.Provisioning;

/// <summary>
/// Hands data replies (1851 memory read, 1853 structure status) to the apply run that asked for them. The controller
/// answers these with a separate reply that carries no tag; with one apply command in flight per controller, the next
/// reply of the expected type for that SCP is the answer. Register before posting, so an early reply is not missed.
/// </summary>
public sealed class ControllerDataReplies
{
    private readonly ConcurrentDictionary<(int ScpNumber, Type ReplyType), TaskCompletionSource<AeroReply>> _waiting = new();

    /// <summary>Waits for the next <typeparamref name="TReply"/> of <paramref name="scpNumber"/>; dispose to stop waiting.</summary>
    public Expectation<TReply> Expect<TReply>(int scpNumber) where TReply : AeroReply
    {
        var key = (scpNumber, typeof(TReply));
        var completion = new TaskCompletionSource<AeroReply>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (_waiting.TryGetValue(key, out var previous))
        {
            previous.TrySetCanceled();
        }

        _waiting[key] = completion;
        return new Expectation<TReply>(this, key, completion);
    }

    /// <returns>True when an apply run was waiting for this reply.</returns>
    public bool Deliver(AeroReply reply)
    {
        if (_waiting.TryRemove((reply.ScpNumber, reply.GetType()), out var completion))
        {
            return completion.TrySetResult(reply);
        }

        return false;
    }

    private void Remove((int, Type) key, TaskCompletionSource<AeroReply> completion) =>
        _waiting.TryRemove(new KeyValuePair<(int, Type), TaskCompletionSource<AeroReply>>(key, completion));

    public sealed class Expectation<TReply>(ControllerDataReplies owner, (int, Type) key, TaskCompletionSource<AeroReply> completion)
        : IDisposable where TReply : AeroReply
    {
        /// <returns>The reply, or null when none came within <paramref name="timeout"/>.</returns>
        public async Task<TReply?> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
        {
            try
            {
                return (TReply)await completion.Task.WaitAsync(timeout, cancellationToken);
            }
            catch (TimeoutException)
            {
                return null;
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return null;  // replaced by a newer expectation
            }
        }

        public void Dispose() => owner.Remove(key, completion);
    }
}
