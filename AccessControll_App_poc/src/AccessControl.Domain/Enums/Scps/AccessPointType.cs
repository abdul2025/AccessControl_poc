namespace AccessControl.Domain.Enums.Scps;

/// <summary>
/// What kind of opening an access point controls. Display only: the controller treats every access point the same
/// way (an ACR, command 115 — reader, lock relay, optional contact and exit input), and the HID SDK has no field for
/// it, so it is not part of the published configuration snapshot and never changes a command.
/// </summary>
public enum AccessPointType
{
    Door = 1,
    Gate = 2,
    Turnstile = 3,
    Barrier = 4,
}
