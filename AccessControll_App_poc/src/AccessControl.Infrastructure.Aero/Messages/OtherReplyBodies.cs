using HID.Aero.ScpdNet.Wrapper;

namespace AccessControl.Infrastructure.Aero.Messages;

/// <summary>
/// For reply types the Gateway does not decode yet (<see cref="OtherReply"/>): the matching <c>SCPReplyMessage</c> body,
/// written as JSON so the reply is stored complete (docs/plans/step-9a-part1-controller-activity-log.md §3.2). Each
/// reply type is paired with the wrapper field of the same name (HIDAeroWrap64.dll 4.7.1.32, SDK package 4.7.1.41); a type with no body, or
/// one the wrapper left empty, gives no detail — the reply type number and name are still stored.
/// </summary>
internal static class OtherReplyBodies
{
    public static string? DetailJson(SCPReplyMessage message) => WrapperFieldJson.ToJson(Body(message));

    private static object? Body(SCPReplyMessage message) => (enSCPReplyType)message.ReplyType switch
    {
        enSCPReplyType.enSCPReplyUTAGReport => message.utags,
        enSCPReplyType.enSCPReplySrMsp1Drvr => message.sts_drvr,
        enSCPReplyType.enSCPReplySrMp => message.sts_mp,
        enSCPReplyType.enSCPReplySrCp => message.sts_cp,
        enSCPReplyType.enSCPReplySrTz => message.sts_tz,
        enSCPReplyType.enSCPReplySrTv => message.sts_tv,
        enSCPReplyType.enSCPReplySrMpg => message.sts_mpg,
        enSCPReplyType.enSCPReplySrArea => message.sts_area,
        enSCPReplyType.enSCPReplyDualPort => message.dual_prt,
        enSCPReplyType.enSCPReplyBioAddResult => message.bio_result,
        enSCPReplyType.enSCPReplyCmndStatusExt => message.cmnd_sts_ext,
        enSCPReplyType.enSCPReplyLoginInfo => message.login_info,
        enSCPReplyType.enSCPReplyPkgInfo => message.pkg_info,
        enSCPReplyType.enSCPReplyWebConfigNotes => message.web_notes,
        enSCPReplyType.enSCPReplyWebConfigNetwork => message.web_network,
        enSCPReplyType.enSCPReplyWebConfigHostCommPrim => message.web_host_comm_prim,
        enSCPReplyType.enSCPReplyWebConfigSessionTmr => message.web_session_tmr,
        enSCPReplyType.enSCPReplyWebConfigWebConn => message.web_conn,
        enSCPReplyType.enSCPReplyWebConfigAutoSave => message.web_auto_save,
        enSCPReplyType.enSCPReplyWebConfigNetDiag => message.web_net_diag,
        enSCPReplyType.enSCPReplyWebConfigTimeServer => message.web_time_server,
        enSCPReplyType.enSCPReplyWebConfigDiagnostics => message.web_diagnostics,
        enSCPReplyType.enSCPReplyCertInfo => message.cert_info,
        enSCPReplyType.enSCPReplyElevRelayInfo => message.elev_relay_info,
        enSCPReplyType.enSCPReplyFileInfo => message.file_info,
        enSCPReplyType.enSCPReplyOsdpPassthrough => message.osdp_passthrough,
        enSCPReplyType.enSCPReplySioRelayCounts => message.sio_relay_counts,
        enSCPReplyType.enSCPHidMfgInfo => message.hid_mfg_info,
        enSCPReplyType.enSCPReplyMP => message.mp,
        enSCPReplyType.enSCPReplyCP => message.cp,
        enSCPReplyType.enSCPReplyACR => message.acr,
        enSCPReplyType.enSCPReplyAlvl => message.alvl,
        enSCPReplyType.enSCPReplyTrgr => message.trgr,
        enSCPReplyType.enCcSioReply => message.sio_reply,
        enSCPReplyType.enSCPReplyTimezone => message.tz,
        enSCPReplyType.enSCPReplyHoliday => message.hldy,
        enSCPReplyType.enSCPReplyAdbs => message.adbs,
        enSCPReplyType.enSCPReplyTrgr128 => message.trgr128,
        enSCPReplyType.enSCPReplyAccException => message.acc_excpt,
        enSCPReplyType.enSCPReplyCard => message.adbc,
        enSCPReplyType.enSCPReplyCard255FF => message.adbc255FF,
        _ => null,
    };
}
