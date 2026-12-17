namespace AccessControl.Domain.Enums.Scps;

/// <summary>
/// Reader models (spec §2). The model is never sent to the controller (command 112 has no field for it), but it decides
/// whether the reader has a keypad. Which interface a reader uses is chosen separately (<see cref="ReaderInterface"/>).
/// </summary>
public enum ReaderModel
{
    /// <summary>Not in this phase (spec §1.3). Not offered; kept because stored readers and published versions use it.</summary>
    VL70LF = 1,

    /// <summary>Signo without the exact model. Not offered since 2026-12-17; kept for readers saved before that.</summary>
    Signo = 2,

    Signo20 = 3,
    Signo40 = 4,
    Signo20K = 5,
    Signo40K = 6,

    /// <summary>Signo 40 with a mechanical keypad.</summary>
    Signo40T = 7,
}
