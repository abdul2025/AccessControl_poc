using AccessControl.Domain.Catalog;
using HID.Aero.ScpdNet.Wrapper;

namespace AccessControl.Infrastructure.Aero.Configuration;

/// <summary>
/// Builds the wrapper structures for the hardware configuration commands 108–115. Fixed values follow HID's
/// Getting Started guide ch. 04 and the aero_config_files samples; the rules that turn our data into SDK values are in
/// docs/plans/step-4-sdk-commands.md §6 and docs/plans/step-4-publish-and-provisioning.md §4.
/// </summary>
internal static class HardwareConfigurationCommands
{
    /// <summary>A point, reader or relay that is not used: SIO −1 (the SDK's "none"), number 0.</summary>
    public const short NotUsed = -1;

    private const int InternalPortBaud = 0;          // not used on the internal port
    private const int Rs485DefaultBaud = -1;         // driver default (guide ch. 04, AeroChat sample)
    private const int SioReplyTimeMilliseconds = 90; // HID default
    private const short SioErrorMax = 3;             // e_max: retries before the SIO is reported offline

    public static CC_MSP1 SioDriver(short scpNumber, short msp1Number, short portNumber, bool isInternal) => new()
    {
        lastModified = 0,
        scp_number = scpNumber,
        msp1_number = msp1Number,
        port_number = portNumber,
        baud_rate = isInternal ? InternalPortBaud : Rs485DefaultBaud,
        reply_time = SioReplyTimeMilliseconds,
        nProtocol = 0,  // X1100 / X100 / X200 / X300
        nDialect = 0,
    };

    /// <summary>
    /// Sent twice: disabled before its points are configured and enabled afterwards, so the board does not report
    /// changes of state for half-configured points (SDK §5.15).
    /// </summary>
    public static CC_SIO Sio(short scpNumber, short sioNumber, SioModelSpec model, short msp1Number, short address, bool enable) => new()
    {
        lastModified = 0,
        scp_number = scpNumber,
        sio_number = sioNumber,
        nInputs = (short)model.Inputs,
        nOutputs = (short)model.Outputs,
        nReaders = (short)model.ReaderSlots,
        model = (short)model.Model,
        revision = 0,
        ser_num_low = 0,
        ser_num_high = -1,  // do not check the board's serial number
        enable = (short)(enable ? 1 : 0),
        port = msp1Number,
        channel_out = 0,
        channel_in = 0,
        address = address,
        e_max = SioErrorMax,
        flags = 0,
    };

    public static CC_IP Input(short scpNumber, short sioNumber, short inputNumber, short circuitType, short debounce) => new()
    {
        lastModified = 0,
        scp_number = scpNumber,
        sio_number = sioNumber,
        input = inputNumber,
        icvt_num = circuitType,
        debounce = debounce,
        hold_time = 0,
    };

    public static CC_OP Output(short scpNumber, short sioNumber, short outputNumber) => new()
    {
        lastModified = 0,
        scp_number = scpNumber,
        sio_number = sioNumber,
        output = outputNumber,
        mode = 0,  // online: normal · offline: no change
    };

    public static CC_RDR Reader(
        short scpNumber,
        short sioNumber,
        short readerNumber,
        short dataFormat,
        short keypadMode,
        short ledDriveMode,
        short osdpFlags) => new()
    {
        lastModified = 0,
        scp_number = scpNumber,
        sio_number = sioNumber,
        reader = readerNumber,
        dt_fmt = dataFormat,
        keypad_mode = keypadMode,
        led_drive_mode = ledDriveMode,
        osdp_flags = osdpFlags,
        device_id = 0,
    };

    public static CC_MP MonitorPoint(short scpNumber, short monitorPointNumber, short sioNumber, short inputNumber) => new()
    {
        lastModified = 0,
        scp_number = scpNumber,
        mp_number = monitorPointNumber,
        sio_number = sioNumber,
        ip_number = inputNumber,
        lf_code = 0,  // log every change of state
        mode = 0,     // normal
        delay_entry = 0,
        delay_exit = 0,
    };

    public static CC_CP ControlPoint(short scpNumber, short controlPointNumber, short sioNumber, short outputNumber, short pulseSeconds) => new()
    {
        lastModified = 0,
        scp_number = scpNumber,
        cp_number = controlPointNumber,
        sio_number = sioNumber,
        op_number = outputNumber,
        dflt_pulse = pulseSeconds,
    };
}
