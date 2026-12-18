namespace AccessControl.Domain.Enums.ControllerCommands;

/// <summary>
/// What a user asked the controller to do right now (spec §3.3 outbox; §3.7 rule 9: operational, not versioned). The
/// outbox speaks domain language; the Gateway translates each kind into SDK commands.
/// </summary>
public enum ControllerCommandKind
{
    /// <summary>Pair an OSDP Secure Channel reader with the controller (308 mode 29 on the reader's ACR).</summary>
    StartReaderLinking = 1,

    /// <summary>Stop a linking attempt that is still waiting (308 mode 30).</summary>
    AbortReaderLinking = 2,

    // 3 and 4 were the simulated card reads (342 / 331), removed 2026-12-18: do not reuse these values.
}
