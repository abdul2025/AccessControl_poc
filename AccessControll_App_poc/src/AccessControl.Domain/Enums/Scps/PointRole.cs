namespace AccessControl.Domain.Enums.Scps;

/// <summary>
/// What an input or relay is used for. Derived from the configuration, never typed by a user, and decided with the
/// same rules the command compiler uses: a monitored input becomes a monitor point (113), a relay that is not a door
/// lock becomes a control point (114), door points belong to the door's ACR (115).
/// </summary>
public enum PointRole
{
    Unused = 1,
    DoorContact = 2,
    ExitButton = 3,
    DoorLock = 4,

    /// <summary>A monitored general input that no door uses (→ monitor point, change-of-state events).</summary>
    AlarmInput = 5,

    /// <summary>TAMPER / AC FAIL / BATT FAIL that is monitored (→ monitor point).</summary>
    EnclosurePower = 6,

    /// <summary>TAMPER / AC FAIL / BATT FAIL that is not monitored yet (no events until the wiring is confirmed).</summary>
    EnclosurePowerNotMonitored = 7,

    /// <summary>A relay that no door locks with (→ control point, can be switched by the host later).</summary>
    AuxiliaryRelay = 8,
}

/// <summary>The derivation rules for <see cref="PointRole"/>; mirrors ScpConfigurationCompiler (113 / 114 / 115).</summary>
public static class PointRoles
{
    public static PointRole ForInput(DedicatedInput dedicated, bool monitored, bool isDoorContact, bool isExitButton)
    {
        if (isDoorContact)
        {
            return PointRole.DoorContact;
        }

        if (isExitButton)
        {
            return PointRole.ExitButton;
        }

        if (dedicated != DedicatedInput.None)
        {
            return monitored ? PointRole.EnclosurePower : PointRole.EnclosurePowerNotMonitored;
        }

        return monitored ? PointRole.AlarmInput : PointRole.Unused;
    }

    /// <summary>Every relay that is not a door lock is compiled as a control point.</summary>
    public static PointRole ForOutput(bool isDoorLock) => isDoorLock ? PointRole.DoorLock : PointRole.AuxiliaryRelay;
}
