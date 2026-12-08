using HID.Aero.ScpdNet.Wrapper;

namespace AccessControl.Infrastructure.Aero.Messages;

/// <summary>
/// Picks a transaction's body from <c>SCPReplyMessage.tran</c> — one field per transaction type — and writes it as JSON
/// (docs/plans/step-9a-part1-controller-activity-log.md §3.3). Types from the wrapper's <c>tranType</c> enum, fields from
/// <c>SCPReplyTransaction</c> (HIDAeroWrap64.dll 4.7.1.32, SDK package 4.7.1.41), bodies per SDK §11.10. A type without a body here (or one
/// the wrapper left empty) gives no detail; the transaction itself is still stored.
/// </summary>
internal static class TransactionDetailMapper
{
    /// <summary>SDK §11.10.2: TypeSys codes 2 / 3 (host communication offline / online) report <c>sys_comm</c>; the other codes <c>sys</c>.</summary>
    private const short HostCommOffline = 2;
    private const short HostCommOnline = 3;

    public static string? DetailJson(SCPReplyMessage.SCPReplyTransaction tran) => WrapperFieldJson.ToJson(Body(tran));

    private static object? Body(SCPReplyMessage.SCPReplyTransaction tran) => (tranType)tran.tran_type switch
    {
        tranType.tranTypeSys => tran.tran_code is HostCommOffline or HostCommOnline ? tran.sys_comm : tran.sys,
        tranType.tranTypeSioComm => tran.s_comm,
        tranType.tranTypeCardBin => tran.c_bin,
        tranType.tranTypeCardBcd => tran.c_bcd,
        tranType.tranTypeCardFull => tran.c_full,
        tranType.tranTypeCardID => tran.c_id,
        tranType.tranTypeCoS => tran.cos,
        tranType.tranTypeREX => tran.rex,
        tranType.tranTypeCoSDoor => tran.door,
        tranType.tranTypeProcedure => tran.proc,
        tranType.tranTypeUserCmnd => tran.usrcmd,
        tranType.tranTypeActivate => tran.act,
        tranType.tranTypeAcr => tran.acr,
        tranType.tranTypeMpg => tran.mpg,
        tranType.tranTypeArea => tran.area,
        tranType.tranTypeUseLimit => tran.c_uselimit,
        tranType.tranTypeWebActivity => tran.web_activity,
        tranType.tranTypeDblCardFull => tran.c_fulldbl,
        tranType.tranTypeDblCardID => tran.c_iddbl,
        tranType.tranTypeOperatingMode => tran.oper_mode,
        tranType.tranTypeOAL => tran.oal,
        tranType.tranTypeCoSElevator => tran.floor,
        tranType.tranTypeFileDownloadStatus => tran.file_download,
        tranType.tranTypeBatchReport => tran.batch_report,
        tranType.tranTypeCoSElevatorAccess => tran.elev_access,
        tranType.tranTypeI64CardFull => tran.c_fulli64,
        tranType.tranTypeI64CardID => tran.c_idi64,
        tranType.tranTypeI64CardFullIc32 => tran.c_fulli64i32,
        tranType.tranTypeAcrExtFeatureStls => tran.extfeat_stls,
        tranType.tranTypeAcrExtFeatureCoS => tran.extfeat_cos,
        tranType.tranTypeAsci => tran.t_diag,
        tranType.tranTypeSioDiag => tran.s_diag,
        _ => null,
    };
}
