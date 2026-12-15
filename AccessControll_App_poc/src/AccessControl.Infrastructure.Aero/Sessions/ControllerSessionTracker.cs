using System.Collections.Concurrent;
using AccessControl.Infrastructure.Aero.Messages;

namespace AccessControl.Infrastructure.Aero.Sessions;

/// <summary>
/// Tracks each controller connection ("session") so the acceptance sequence runs exactly once per connection.
/// The driver reports Communication OK more than once while a controller connects; only the transition from
/// not-online to online starts a new session.
/// </summary>
public sealed class ControllerSessionTracker
{
    private readonly ConcurrentDictionary<int, SessionState> _sessions = new();

    /// <returns>True when this status starts a new session (the controller just came online).</returns>
    public bool OnCommStatus(CommStatusReply status)
    {
        var startedNewSession = false;
        _sessions.AddOrUpdate(
            status.ScpNumber,
            _ =>
            {
                startedNewSession = status.IsOnline;
                return new SessionState(status.IsOnline, AcceptanceStarted: false);
            },
            (_, current) =>
            {
                if (status.IsOnline && !current.Online)
                {
                    startedNewSession = true;
                    return new SessionState(Online: true, AcceptanceStarted: false);
                }

                return status.IsOnline ? current : new SessionState(Online: false, AcceptanceStarted: false);
            });

        return startedNewSession;
    }

    /// <summary>
    /// Claims the acceptance of the current session. True only for the first caller per session; an ID report
    /// that arrives before any comm status is treated as the start of a session.
    /// </summary>
    public bool TryBeginAcceptance(int scpNumber)
    {
        var claimed = false;
        _sessions.AddOrUpdate(
            scpNumber,
            _ =>
            {
                claimed = true;
                return new SessionState(Online: true, AcceptanceStarted: true);
            },
            (_, current) =>
            {
                if (current.AcceptanceStarted)
                {
                    return current;
                }

                claimed = true;
                return new SessionState(Online: true, AcceptanceStarted: true);
            });

        return claimed;
    }

    /// <summary>The host removed the connection itself (IP Server 208): the next online status starts a new session.</summary>
    public void MarkOffline(int scpNumber) => _sessions[scpNumber] = new SessionState(Online: false, AcceptanceStarted: false);

    /// <summary>The driver last reported this SCP online.</summary>
    public bool IsOnline(int scpNumber) => _sessions.TryGetValue(scpNumber, out var state) && state.Online;

    private sealed record SessionState(bool Online, bool AcceptanceStarted);
}
