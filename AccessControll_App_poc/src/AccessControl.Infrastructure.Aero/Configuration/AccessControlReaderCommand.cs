using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Enums.Scps;
using HID.Aero.ScpdNet.Wrapper;
using static AccessControl.Infrastructure.Aero.Configuration.HardwareConfigurationCommands;

namespace AccessControl.Infrastructure.Aero.Configuration;

/// <summary>
/// Command 115 for a door. A door with an exit reader becomes two paired ACRs (SDK §8.1.3; plan §4.1): the entry ACR
/// controls the door, the exit ACR only reads and hands its requests to the entry ACR, so IN and OUT events carry
/// different ACR numbers. Same pattern as HID's 04_four_osdp_readers sample (master / slave).
/// </summary>
internal static class AccessControlReaderCommand
{
    private const short SingleReader = 0;     // ACR_A_SINGLE
    private const short PairedPrimary = 1;    // controls the door
    private const short PairedSecondary = 2;  // does not control the door
    private const short StrikeOffWhenDoorOpens = 1;  // ACR_S_OPEN
    private const short NoCardFormats = 0;    // a cleared ACR reads no reader
    private const short FilterFlag = 32;      // ACR_F_FILTER, as in the guide
    /// <summary>
    /// 115 offline_mode 3 = Locked, REX active (SDK §8.8): when the SIO loses its controller the door stays locked but
    /// the exit button still opens it. The guide's 1 (disabled) would also stop the exit button. Decided 2026-12-02
    /// (spec open item 6).
    /// </summary>
    private const short OfflineMode = 3;
    private const short DefaultLedMode = 1;
    private const short AntiPassbackDelay = 20;

    /// <param name="cardFormats">
    /// 115 <c>cd_format</c> bitmap (<see cref="CardFormatCommands.Mask"/>): the formats this ACR decodes. 0 = none, so
    /// every card comes back as raw bits (3:1, spec §7.4).
    /// </param>
    public static CC_ACR Entry(short scpNumber, SnapshotDoor door, short cardFormats) =>
        door.ExitAcrNumber is { } exitAcr
            ? Build(scpNumber, door, door.Number, PairedPrimary, exitAcr, door.EntryReader, door.AccessMode, controlsDoor: true, cardFormats)
            : Build(scpNumber, door, door.Number, SingleReader, pairAcrNumber: -1, door.EntryReader, door.AccessMode, controlsDoor: true, cardFormats);

    /// <summary>The exit ACR runs in its own mode: the two ACRs of a pair need not share one (SDK §8.2).</summary>
    public static CC_ACR Exit(short scpNumber, SnapshotDoor door, short exitAcrNumber, SnapshotPointRef exitReader, short cardFormats) =>
        Build(scpNumber, door, exitAcrNumber, PairedSecondary, door.Number, exitReader, door.EffectiveExitAccessMode, controlsDoor: false, cardFormats);

    /// <summary>
    /// An ACR number that is no longer in the configuration: every link −1 ("not used", SDK §8.2), so it drives no relay
    /// and reads no reader, and default mode 1 (disabled). The compiler follows it with 308 mode 1 so it is disabled now,
    /// not only after the next warm start.
    /// </summary>
    public static CC_ACR Cleared(short scpNumber, short acrNumber)
    {
        var acr = new CC_ACR
        {
            lastModified = 0,
            scp_number = scpNumber,
            acr_number = acrNumber,
            access_cfg = SingleReader,
            pair_acr_number = -1,
            rdr_sio = NotUsed,
            rdr_number = -1,
            strk_sio = NotUsed,
            strk_number = -1,
            strike_t_min = 1,
            strike_t_max = 1,
            strike_mode = StrikeOffWhenDoorOpens,
            door_sio = NotUsed,
            door_number = -1,
            dc_held = 1,
            rex0_sio = NotUsed,
            rex0_number = -1,
            rex1_sio = NotUsed,
            rex1_number = -1,
            altrdr_sio = NotUsed,
            altrdr_number = -1,
            altrdr_spec = 0,
            cd_format = NoCardFormats,
            apb_mode = 0,
            apb_in = 0,
            apb_to = 0,
            spare = 0,
            actl_flags = FilterFlag,
            offline_mode = OfflineMode,
            default_mode = AcrModeDisabled,
            default_led_mode = DefaultLedMode,
            pre_alarm = 0,
            apb_delay = 0,
            strk_t2 = 0,
            dc_held2 = 0,
            strk_follow_pulse = 0,
            strk_follow_delay = 0,
            nAuthModFlags = 0,
        };
        acr.rex_tzmask[0] = 0;
        acr.rex_tzmask[1] = 0;
        return acr;
    }

    /// <summary>SDK §8.2: <c>dc_held</c> is in 2-second units (1–32767); the door stores seconds.</summary>
    public static short HeldOpenUnits(short heldOpenSeconds) => (short)Math.Max(1, (heldOpenSeconds + 1) / 2);

    private static CC_ACR Build(
        short scpNumber,
        SnapshotDoor door,
        short acrNumber,
        short accessConfiguration,
        short pairAcrNumber,
        SnapshotPointRef reader,
        DoorAccessMode accessMode,
        bool controlsDoor,
        short cardFormats)
    {
        var strike = controlsDoor ? door.Lock : null;
        var contact = controlsDoor ? door.DoorContact : null;
        var exitButton = controlsDoor ? door.ExitButton : null;

        var acr = new CC_ACR
        {
            lastModified = 0,
            scp_number = scpNumber,
            acr_number = acrNumber,
            access_cfg = accessConfiguration,
            pair_acr_number = pairAcrNumber,
            rdr_sio = reader.Sio,
            rdr_number = reader.Number,
            strk_sio = Sio(strike),
            strk_number = Number(strike),
            strike_t_min = door.StrikeMinSeconds,
            strike_t_max = door.StrikeMaxSeconds,
            strike_mode = StrikeOffWhenDoorOpens,
            door_sio = Sio(contact),
            door_number = Number(contact),
            dc_held = HeldOpenUnits(door.HeldOpenSeconds),
            rex0_sio = Sio(exitButton),
            rex0_number = Number(exitButton),
            rex1_sio = NotUsed,  // the SDK advises triggers instead of a second REX
            rex1_number = 0,
            altrdr_sio = NotUsed,
            altrdr_number = 0,
            altrdr_spec = 0,     // ACR_AR_NONE
            cd_format = cardFormats,
            apb_mode = 0,
            apb_in = 0,
            apb_to = 0,
            spare = 0,
            actl_flags = FilterFlag,
            offline_mode = OfflineMode,
            default_mode = (short)accessMode,
            default_led_mode = DefaultLedMode,
            pre_alarm = 0,
            apb_delay = AntiPassbackDelay,
            strk_t2 = 0,
            dc_held2 = 0,
            strk_follow_pulse = 0,
            strk_follow_delay = 0,
            nAuthModFlags = 0,
        };
        acr.rex_tzmask[0] = 0;
        acr.rex_tzmask[1] = 0;
        return acr;
    }

    private static short Sio(SnapshotPointRef? point) => point?.Sio ?? NotUsed;

    private static short Number(SnapshotPointRef? point) => point?.Number ?? 0;
}
