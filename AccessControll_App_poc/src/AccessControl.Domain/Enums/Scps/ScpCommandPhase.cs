namespace AccessControl.Domain.Enums.Scps;

/// <summary>
/// Where a command sits in the full sequence the Gateway runs on a connection
/// (docs/plans/configuration-lifecycle-explained.md). Only <see cref="Configuration"/> belongs to the published version:
/// it is what the command hash covers and what a download sends. The other phases are shown for the full picture.
/// </summary>
public enum ScpCommandPhase
{
    /// <summary>Accept the connection: sent on every connection (1107, 1105, 1116, 302).</summary>
    Connection = 1,

    /// <summary>Read what the controller already holds (1853, 1851); decides whether a download is needed.</summary>
    Check = 2,

    /// <summary>The published configuration (108–115); sent only when the controller is out of date.</summary>
    Configuration = 3,

    /// <summary>After a successful download: marker, save to flash; then event reporting (1852, 211, 303).</summary>
    Finish = 4,
}
