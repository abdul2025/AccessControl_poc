namespace AccessControl.Domain.Enums.ControllerActivity;

/// <summary>What a transaction came from, grouped for the Activity page's Source filter (HID source types, SDK §11.10).</summary>
public enum TransactionSourceGroup
{
    /// <summary>The controller itself: diagnostics, host communication, local events, login service.</summary>
    Controller = 1,

    /// <summary>I/O boards (SIOs): diagnostics, communication, cabinet tamper, power, emergency.</summary>
    Boards = 2,

    /// <summary>Inputs configured as monitor points (command 113).</summary>
    Inputs = 3,

    /// <summary>Relays configured as control points (command 114).</summary>
    Relays = 4,

    /// <summary>Access points (ACRs): card reads, door contact, exit buttons, reader tamper.</summary>
    AccessPoints = 5,

    /// <summary>Time zones, procedures, triggers, monitor point groups, areas, and any type not listed.</summary>
    Other = 6,
}
