using HID.Aero.ScpdNet.Wrapper;

namespace AccessControl.Infrastructure.Aero.Messages;

/// <summary>The only place that reads wrapper reply fields; everything downstream uses <see cref="AeroReply"/>.</summary>
internal static class AeroReplyMapper
{
    public static AeroReply Map(SCPReplyMessage message, DateTimeOffset receivedAtUtc)
    {
        var scp = message.SCPId;

        return message.ReplyType switch
        {
            (int)enSCPReplyType.enSCPReplyCommStatus => new CommStatusReply(
                scp,
                receivedAtUtc,
                message.comm.nChannelId,
                message.comm.status,
                (int)message.comm.error_code,
                message.comm.current_primary_comm,
                message.comm.previous_primary_comm),

            (int)enSCPReplyType.enSCPReplyIDReport => new IdReportReply(
                scp,
                receivedAtUtc,
                message.id.device_id,
                message.id.device_ver,
                // HID AeroChat: minor 313 = 31.3, so firmware "1.31.3" (bench X1100A, 2026-12-23).
                $"{message.id.sft_rev_major}.{message.id.sft_rev_minor / 10}.{message.id.sft_rev_minor % 10}",
                message.id.serial_number,
                FormatMac(message.id.mac_addr),
                message.id.scp_id,
                DateTimeOffset.FromUnixTimeSeconds(message.id.e_sec),
                message.id.db_max,
                message.id.db_active,
                message.id.dip_switch_pwrup,
                message.id.dip_switch_current,
                message.id.tls_status,
                message.id.firmware_advisory,
                message.id.nOemCode),

            (int)enSCPReplyType.enSCPReplyCmndStatus => CommandStatus(scp, receivedAtUtc, message.cmnd_sts),

            (int)enSCPReplyType.enSCPReplyMemRead when message.mem_read is { } memory => new MemoryReadReply(
                scp,
                receivedAtUtc,
                memory.nType,
                memory.nBase,
                memory.nSize,
                Bytes(memory.nData, memory.nSize)),

            (int)enSCPReplyType.enSCPReplyStrStatus when message.str_sts is { } structures => new StructureStatusReply(
                scp,
                receivedAtUtc,
                (structures.sStrSpec ?? [])
                    .Take(Math.Clamp((int)structures.nListLength, 0, structures.sStrSpec?.Length ?? 0))
                    .Select(spec => new StructureStatus(spec.nStrType, spec.nRecords, spec.nRecSize, spec.nActive))
                    .ToList()),

            (int)enSCPReplyType.enSCPReplyNAK => new NakReply(
                scp,
                receivedAtUtc,
                message.nak.reason,
                message.nak.data,
                message.nak.description_code,
                message.nak.command is { } bytes ? Convert.ToHexString(bytes, 0, Math.Min(bytes.Length, 20)) : string.Empty),

            (int)enSCPReplyType.enSCPReplyTransaction => new TransactionReply(
                scp,
                receivedAtUtc,
                message.tran.ser_num,
                DateTimeOffset.FromUnixTimeSeconds((uint)message.tran.time),
                message.tran.source_type,
                message.tran.source_number,
                message.tran.tran_type,
                message.tran.tran_code,
                CardData(message.tran)),

            (int)enSCPReplyType.enSCPReplyTranStatus when message.tran_sts is { } log => new TransactionLogStatusReply(
                scp,
                receivedAtUtc,
                log.capacity,
                log.oldest,
                log.last_rprtd,
                log.last_loggd,
                log.disabled != 0),

            (int)enSCPReplyType.enSCPReplySrSio => SioStatus(scp, receivedAtUtc, message.sts_sio),

            (int)enSCPReplyType.enSCPReplySrAcr => new AcrStatusReply(
                scp,
                receivedAtUtc,
                message.sts_acr.number,
                message.sts_acr.mode,
                message.sts_acr.rdr_status,
                message.sts_acr.strk_status,
                message.sts_acr.door_status,
                message.sts_acr.ap_status),

            _ => new OtherReply(scp, receivedAtUtc, message.ReplyType),
        };
    }

    /// <summary>
    /// Card fields of a card transaction; null for every other type. 32-bit values are unsigned on the card (a 32-bit
    /// card number goes up to 4,294,967,295), so they are read as <c>uint</c>. The wrapper's card parts are classes: a
    /// missing one gives no card data instead of an exception in the reply loop.
    /// </summary>
    private static CardTransactionData? CardData(SCPReplyMessage.SCPReplyTransaction tran) => tran.tran_type switch
    {
        (short)tranType.tranTypeCardBin when tran.c_bin is not null => RawCard(tran.c_bin),
        (short)tranType.tranTypeCardFull when tran.c_full is not null => new(null, null, tran.c_full.format_number, (uint)tran.c_full.facility_code,
            (uint)tran.c_full.cardholder_id, (ushort)tran.c_full.issue_code),
        (short)tranType.tranTypeDblCardFull when tran.c_fulldbl is not null => new(null, null, tran.c_fulldbl.format_number, (uint)tran.c_fulldbl.facility_code,
            (long)tran.c_fulldbl.cardholder_id, (ushort)tran.c_fulldbl.issue_code),
        (short)tranType.tranTypeI64CardFull when tran.c_fulli64 is not null => new(null, null, tran.c_fulli64.format_number, (uint)tran.c_fulli64.facility_code,
            tran.c_fulli64.cardholder_id, (ushort)tran.c_fulli64.issue_code),
        (short)tranType.tranTypeI64CardFullIc32 when tran.c_fulli64i32 is not null => new(null, null, tran.c_fulli64i32.format_number, (uint)tran.c_fulli64i32.facility_code,
            tran.c_fulli64i32.cardholder_id, (uint)tran.c_fulli64i32.issue_code),
        (short)tranType.tranTypeCardID when tran.c_id is not null => new(null, null, tran.c_id.format_number, null, (uint)tran.c_id.cardholder_id, null),
        (short)tranType.tranTypeDblCardID when tran.c_iddbl is not null => new(null, null, tran.c_iddbl.format_number, null, (long)tran.c_iddbl.cardholder_id, null),
        (short)tranType.tranTypeI64CardID when tran.c_idi64 is not null => new(null, null, tran.c_idi64.format_number, null, tran.c_idi64.cardholder_id, null),
        _ => null,
    };

    /// <summary>The NAK part is filled only when the controller refused the command (SDK: status other than OK).</summary>
    private static CommandStatusReply CommandStatus(int scp, DateTimeOffset receivedAtUtc, SCPReplyMessage.SCPReplyCmndStatus status) =>
        status.status == CommandStatusReply.StatusOk || status.nak is null
            ? new CommandStatusReply(scp, receivedAtUtc, status.sequence_number, status.status)
            : new CommandStatusReply(scp, receivedAtUtc, status.sequence_number, status.status, status.nak.reason, status.nak.description_code);

    /// <summary>nData is a fixed buffer; only the reported size is kept.</summary>
    private static byte[] Bytes(byte[]? data, int size) =>
        data is null ? [] : data[..Math.Clamp(size, 0, data.Length)];

    /// <summary>bit_array is a fixed buffer (100 bytes); only the bytes holding bit_count bits are kept.</summary>
    private static CardTransactionData RawCard(SCPReplyMessage.TypeCardBin raw)
    {
        var bytes = raw.bit_array ?? [];
        var length = Math.Clamp((raw.bit_count + 7) / 8, 0, bytes.Length);
        return new CardTransactionData(raw.bit_count, bytes[..length], null, null, null, null);
    }

    /// <summary>The arrays are fixed-size buffers (ip_stat[32], op_stat[16], rdr_stat[8]); only the reported counts are valid.</summary>
    private static SioStatusReply SioStatus(int scp, DateTimeOffset receivedAtUtc, SCPReplyMessage.SCPReplySrSio sio)
    {
        var online = sio.com_status == SioStatusReply.Online;
        return new SioStatusReply(
            scp,
            receivedAtUtc,
            sio.number,
            sio.com_status,
            online ? sio.ct_stat : (short)0,
            online ? sio.pw_stat : (short)0,
            online ? Take(sio.ip_stat, sio.inputs) : [],
            online ? Take(sio.op_stat, sio.outputs) : [],
            online ? Take(sio.rdr_stat, sio.readers) : []);
    }

    private static short[] Take(short[]? values, short count) =>
        values is null ? [] : values.Take(Math.Clamp((int)count, 0, values.Length)).ToArray();

    private static string FormatMac(byte[]? bytes) =>
        bytes is { Length: > 0 } ? string.Join(':', bytes.Take(6).Select(value => value.ToString("X2", System.Globalization.CultureInfo.InvariantCulture))) : string.Empty;
}
