namespace AccessControl.Domain.Enums.Scps;

/// <summary>A part of a controller whose live state the Gateway reports (status requests 404 / 407, spec §8.3).</summary>
public enum HardwareElementKind
{
    /// <summary>An SIO board (404 <c>com_status</c>, <c>ct_stat</c>, <c>pw_stat</c>).</summary>
    Sio = 1,

    /// <summary>An input of an SIO (404 <c>ip_stat[n]</c>).</summary>
    Input = 2,

    /// <summary>A relay of an SIO (404 <c>op_stat[n]</c>).</summary>
    Output = 3,

    /// <summary>A reader of an SIO (404 <c>rdr_stat[n]</c>).</summary>
    Reader = 4,

    /// <summary>A door / ACR (407 <c>door_status</c>, <c>ap_status</c>, <c>mode</c>, <c>strk_status</c>).</summary>
    Door = 5,
}
