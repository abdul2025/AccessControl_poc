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

    /// <summary>
    /// Host-simulated raw card read (342, SDK §8.24): bits the ACR handles as if its reader had read them — the card
    /// formats decode them, then the normal access decision. Testing without a card (docs/plans/simulate-card-read.md).
    /// </summary>
    SimulateCardReadRaw = 3,

    /// <summary>Host-simulated decoded card read (331, SDK §8.17): format, facility code and card number, no bit decoding.</summary>
    SimulateCardRead = 4,
}
