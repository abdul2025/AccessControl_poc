namespace AccessControl.Domain.Enums.Scps;

/// <summary>
/// What a user decided about a controller that called in with an unknown serial. "Linked" is not stored: a pending
/// controller is linked exactly when a controller record carries its serial (spec §5.0).
/// </summary>
public enum PendingScpStatus
{
    Pending = 1,

    /// <summary>Hidden from the list; the Gateway keeps ignoring it until a user restores it.</summary>
    Rejected = 2,
}
