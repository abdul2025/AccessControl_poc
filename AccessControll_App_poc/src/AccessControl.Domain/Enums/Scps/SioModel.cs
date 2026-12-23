namespace AccessControl.Domain.Enums.Scps;

/// <summary>
/// SIO (serial I/O) models. Values are the HID model codes used in command 109, except <see cref="X100B"/>: it has
/// the same model code as the X100 (193), so its value is its hardware ID (228, SDK §11.25) and
/// <c>SioModelSpec.HidModelCode</c> gives the code that is sent.
/// </summary>
public enum SioModel
{
    X100 = 193,
    X200 = 194,
    X300 = 195,
    X1100Internal = 196,

    /// <summary>Version B of the X100 (install guide PLT-08111): same I/O and wiring, reports hardware ID 228 instead of 218.</summary>
    X100B = 228,
}
