namespace AccessControl.Domain.Enums.Scps;

/// <summary>
/// Reader models the system offers. The HID document set names no reader catalogue: <b>Signo</b> is the HID reader in
/// every Aero installation guide's wiring drawings (OSDP and Wiegand); <b>VL70LF</b> is the project's reader (spec §2,
/// open item 1). Which interface a reader uses is chosen separately (<see cref="ReaderInterface"/>).
/// </summary>
public enum ReaderModel
{
    VL70LF = 1,
    Signo = 2,
}
