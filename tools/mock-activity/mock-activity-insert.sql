SET NOCOUNT ON;
SET XACT_ABORT ON;
-- MOCK activity log for SCP 1 'Building One' (12a4e548-…): one sandbox session, right after its latest publish.
-- Markers: every DriverMessages.Summary starts with "[MOCK] "; every ControllerTransactions row has serial 900001+ and
-- "mock":true in Detail. Remove with mock-activity-delete.sql.
-- Codes follow HID's AeroChat sample tables (Description.cs) and the wrapper's field / reply-type names (HIDAeroWrap64 4.7.1.32, SDK package 4.7.1.41).
DECLARE @scp uniqueidentifier = '12a4e548-de82-4cf2-6841-08df52e93a8a';
-- The session starts 30 s after this controller's latest publish (so every row is named from that version) and is
-- compressed to end about a minute before now.
DECLARE @now datetimeoffset(7) = TODATETIMEOFFSET(SYSUTCDATETIME(), 0);
DECLARE @t0 datetimeoffset(7) = DATEADD(second, 30, (SELECT MAX(PublishedAtUtc) FROM ScpConfigVersions WHERE ScpId = @scp));
DECLARE @f float = CASE WHEN DATEDIFF(second, @t0, @now) - 60 >= 1500 THEN 1.0 ELSE (DATEDIFF(second, @t0, @now) - 60) / 1500.0 END;

BEGIN TRANSACTION;

-- ===== Driver & controller messages (Kind: 1 Connection, 2 IdReport, 3 Provisioning, 4 CommandStatus, 5 Nak,
-- 6 CommandUnanswered, 7 TransactionLogStatus, 8 TransactionGap, 9 StatusReply, 10 MemoryData, 11 DriverLifecycle)
INSERT INTO DriverMessages (ScpId, DriverScpNumber, ReceivedAtUtc, Kind, ReplyType, ReplyTypeName, IsProblem, Summary, Detail)
SELECT m.ScpId, m.Drv, DATEADD(second, CAST(m.S * @f AS int), @t0), m.Kind, m.RT, m.RTN, m.P, N'[MOCK] ' + m.Summary, m.Detail
FROM (VALUES
 -- an unknown controller calls in
 (1,    NULL, 10000, 0,   1, 2,  'enSCPReplyCommStatus', 0, N'Online — Communication OK (No error), channel 44, new session.',
        N'{"ChannelId":44,"Status":2,"StatusText":"Communication OK","ErrorCode":0,"ErrorText":"No error","PreviousPrimaryComm":2,"CurrentPrimaryComm":3,"NewSession":true}'),
 (2,    NULL, 10000, 1,   2, 4,  'enSCPReplyIDReport', 0, N'ID report: serial 9900077, HID Aero X1100A, firmware 1.33.2, MAC 00:06:8E:01:22:77, stored SCP ID 0, cards 0/100000, TLS status 1, DIP 0, clock offset +3 s.',
        N'{"SerialNumber":9900077,"DeviceId":3,"DeviceName":"HID Aero X1100A","FirmwareVersion":"1.33.2","MacAddress":"00:06:8E:01:22:77","ProgrammedScpId":0,"ClockOffsetSeconds":3.0,"CardCapacity":100000,"CardsStored":0,"DipSwitchesCurrent":0,"TlsStatus":1}'),
 (3,    NULL, 10000, 1,   3, NULL, NULL, 0, N'Serial 9900077 (HID Aero X1100A, firmware 1.33.2) is not linked to a controller record: listed under Available controllers, not accepted.',
        N'{"SerialNumber":9900077,"Outcome":"Available"}'),
 -- Building One connects and is accepted
 (4,    NULL, 1, 60,  1, 2,  'enSCPReplyCommStatus', 0, N'Online — Communication OK (No error), channel 44, new session.',
        N'{"ChannelId":44,"Status":2,"StatusText":"Communication OK","ErrorCode":0,"ErrorText":"No error","PreviousPrimaryComm":2,"CurrentPrimaryComm":3,"NewSession":true}'),
 (5,    NULL, 1, 61,  2, 4,  'enSCPReplyIDReport', 0, N'ID report: serial 9900005, HID Aero X1100A, firmware 1.33.2, MAC 00:06:8E:01:22:05, stored SCP ID 1, cards 0/100000, TLS status 1, DIP 0, clock offset -1 s.',
        N'{"SerialNumber":9900005,"DeviceId":3,"DeviceName":"HID Aero X1100A","FirmwareVersion":"1.33.2","MacAddress":"00:06:8E:01:22:05","ProgrammedScpId":1,"ClockOffsetSeconds":-1.0,"CardCapacity":100000,"CardsStored":0,"DipSwitchesCurrent":0,"TlsStatus":1}'),
 (6,    @scp, 1, 61,  3, NULL, NULL, 0, N'Serial 9900005 is SCP 1 ''Building One'': accepted (1107 / 1105 / 1116 / 302 posted).',
        N'{"SerialNumber":9900005,"Outcome":"Accepted","ScpNumber":1,"Name":"Building One"}'),
 (7,    @scp, 1, 62,  4, 15, 'enSCPReplyCmndStatus', 0, N'1107 ScpDeviceSpecification (tag 101): OK.', N'{"Command":"1107 ScpDeviceSpecification","Tag":101,"Status":1,"StatusText":"OK"}'),
 (8,    @scp, 1, 62,  4, 15, 'enSCPReplyCmndStatus', 0, N'1105 AccessDatabaseSpecification (tag 102): OK.', N'{"Command":"1105 AccessDatabaseSpecification","Tag":102,"Status":1,"StatusText":"OK"}'),
 (9,    @scp, 1, 63,  4, 15, 'enSCPReplyCmndStatus', 0, N'1116 DaylightSavingTimeConfiguration (tag 103): OK.', N'{"Command":"1116 DaylightSavingTimeConfiguration","Tag":103,"Status":1,"StatusText":"OK"}'),
 (10,   @scp, 1, 63,  4, 15, 'enSCPReplyCmndStatus', 0, N'302 TimeSet (tag 104): OK.', N'{"Command":"302 TimeSet","Tag":104,"Status":1,"StatusText":"OK"}'),
 -- apply run: allocations, marker, configuration
 (11,   @scp, 1, 64,  4, 15, 'enSCPReplyCmndStatus', 0, N'1853 StructureStatusRequest (tag 105): OK.', N'{"Command":"1853 StructureStatusRequest","Tag":105,"Status":1,"StatusText":"OK"}'),
 (12,   @scp, 1, 64, 10, 20, 'enSCPReplyStrStatus', 0, N'Structure status (1853): type 5: 32 records, type 6: 615 records, type 7: 388 records, type 8: 64 records.',
        N'{"Structures":[{"StructureType":5,"Records":32},{"StructureType":6,"Records":615},{"StructureType":7,"Records":388},{"StructureType":8,"Records":64}]}'),
 (13,   @scp, 1, 65,  4, 15, 'enSCPReplyCmndStatus', 0, N'1851 MemoryRead (tag 106): OK.', N'{"Command":"1851 MemoryRead","Tag":106,"Status":1,"StatusText":"OK"}'),
 (14,   @scp, 1, 65, 10, 1851, 'enSCPReplyMemRead', 0, N'Memory read (1851): type 3, offset 0, 64 bytes.', N'{"Type":3,"Base":0,"Size":64,"Data":"00000000000000000000000000000000"}'),
 (15,   @scp, 1, 66,  4, 15, 'enSCPReplyCmndStatus', 0, N'108 SioDriver (tag 107): OK.', N'{"Command":"108 SioDriver","Tag":107,"Status":1,"StatusText":"OK"}'),
 (16,   @scp, 1, 66,  4, 15, 'enSCPReplyCmndStatus', 0, N'109 Sio (tag 109): OK.', N'{"Command":"109 Sio","Tag":109,"Status":1,"StatusText":"OK"}'),
 (17,   @scp, 1, 67,  4, 15, 'enSCPReplyCmndStatus', 0, N'110 Input (tag 113): OK.', N'{"Command":"110 Input","Tag":113,"Status":1,"StatusText":"OK"}'),
 (18,   @scp, 1, 68,  4, 15, 'enSCPReplyCmndStatus', 0, N'111 Output (tag 153): OK.', N'{"Command":"111 Output","Tag":153,"Status":1,"StatusText":"OK"}'),
 (19,   @scp, 1, 69,  4, 15, 'enSCPReplyCmndStatus', 0, N'112 Reader (tag 167): OK.', N'{"Command":"112 Reader","Tag":167,"Status":1,"StatusText":"OK"}'),
 (20,   @scp, 1, 69,  4, 15, 'enSCPReplyCmndStatus', 1, N'112 Reader (tag 170): NAK: Command content error (reason 4, description 3).',
        N'{"Command":"112 Reader","Tag":170,"Status":2,"StatusText":"NAK","NakReason":4,"NakReasonText":"Command content error","NakDescriptionCode":3}'),
 (21,   @scp, 1, 70,  4, 15, 'enSCPReplyCmndStatus', 0, N'114 ControlPoint (tag 171): OK.', N'{"Command":"114 ControlPoint","Tag":171,"Status":1,"StatusText":"OK"}'),
 (22,   @scp, 1, 70,  4, 15, 'enSCPReplyCmndStatus', 0, N'115 AccessControlReader (tag 185): OK.', N'{"Command":"115 AccessControlReader","Tag":185,"Status":1,"StatusText":"OK"}'),
 (23,   @scp, 1, 71,  4, 15, 'enSCPReplyCmndStatus', 0, N'308 AcrMode (tag 193): OK.', N'{"Command":"308 AcrMode","Tag":193,"Status":1,"StatusText":"OK"}'),
 (24,   @scp, 1, 71,  4, 15, 'enSCPReplyCmndStatus', 0, N'1102 CardFormatter (tag 198): OK.', N'{"Command":"1102 CardFormatter","Tag":198,"Status":1,"StatusText":"OK"}'),
 (25,   @scp, 1, 72,  4, 15, 'enSCPReplyCmndStatus', 0, N'1852 RemoteMemoryWrite (tag 200): OK.', N'{"Command":"1852 RemoteMemoryWrite","Tag":200,"Status":1,"StatusText":"OK"}'),
 (26,   @scp, 1, 74,  4, 15, 'enSCPReplyCmndStatus', 0, N'211 DualPortControl (tag 201): OK.', N'{"Command":"211 DualPortControl","Tag":201,"Status":1,"StatusText":"OK"}'),
 (27,   @scp, 1, 75,  4, 15, 'enSCPReplyCmndStatus', 0, N'303 SetTransactionLogIndex (tag 203): OK.', N'{"Command":"303 SetTransactionLogIndex","Tag":203,"Status":1,"StatusText":"OK"}'),
 (28,   @scp, 1, 75,  7, 6,  'enSCPReplyTranStatus', 0, N'Transaction log: oldest #899990, last reported #900000, last logged #900000, capacity 60000; reporting on.',
        N'{"Capacity":60000,"Oldest":899990,"LastReported":900000,"LastLogged":900000,"ReportingDisabled":false}'),
 -- live status (hidden unless "Include status replies")
 (29,   @scp, 1, 80,  9, 9,  'enSCPReplySrSio', 0, N'SIO 0 status: online (communication status 3).', N'{"SioNumber":0,"CommStatus":3,"CabinetTamperStatus":0,"PowerStatus":0,"InputStatus":[0,0,0,0,0,0,0],"OutputStatus":[0,0,0,0],"ReaderStatus":[0,0,0,0]}'),
 (30,   @scp, 1, 80,  9, 9,  'enSCPReplySrSio', 0, N'SIO 1 status: online (communication status 3).', N'{"SioNumber":1,"CommStatus":3,"CabinetTamperStatus":0,"PowerStatus":0}'),
 (31,   @scp, 1, 80,  9, 12, 'enSCPReplySrAcr', 0, N'ACR 0 status: mode 5, door status 0, access point status 0.', N'{"AcrNumber":0,"Mode":5,"ReaderStatus":0,"StrikeStatus":0,"DoorStatus":0,"AccessPointStatus":0}'),
 -- a standalone NAK and a status request left unanswered
 (32,   @scp, 1, 300, 5, 3,  'enSCPReplyNAK', 1, N'NAK: Command content error (reason 4, description 12, data 0).', N'{"Reason":4,"ReasonText":"Command content error","DescriptionCode":12,"Data":0}'),
 (33,   @scp, 1, 600, 9, 9,  'enSCPReplySrSio', 1, N'SIO 3 status: offline (communication status 2).', N'{"SioNumber":3,"CommStatus":2,"CabinetTamperStatus":0,"PowerStatus":0}'),
 (34,   @scp, 1, 660, 6, NULL, NULL, 1, N'404 SioStatusRequest (tag 245): no command status within 30 s.', N'{"Command":"404 SioStatusRequest","Tag":245,"TimeoutSeconds":30}'),
 -- network drop and return
 (35,   @scp, 1, 900, 1, 2,  'enSCPReplyCommStatus', 1, N'Offline — Communication failed (Timeout), channel 44.',
        N'{"ChannelId":44,"Status":1,"StatusText":"Communication failed","ErrorCode":1,"ErrorText":"Timeout","PreviousPrimaryComm":3,"CurrentPrimaryComm":2,"NewSession":false}'),
 (36,   @scp, 1, 1080, 1, 2, 'enSCPReplyCommStatus', 0, N'Online — Communication OK (No error), channel 44, new session.',
        N'{"ChannelId":44,"Status":2,"StatusText":"Communication OK","ErrorCode":0,"ErrorText":"No error","PreviousPrimaryComm":2,"CurrentPrimaryComm":3,"NewSession":true}'),
 (37,   @scp, 1, 1082, 4, 15, 'enSCPReplyCmndStatus', 0, N'303 SetTransactionLogIndex (tag 260): OK.', N'{"Command":"303 SetTransactionLogIndex","Tag":260,"Status":1,"StatusText":"OK"}'),
 (38,   @scp, 1, 1083, 8, NULL, NULL, 1, N'Transaction serials #900021–#900022 not received (2): #900020 was followed by #900023.',
        N'{"LastSerial":900020,"NextSerial":900023,"Missing":2}'),
 (39,   @scp, 1, 1200, 9, 9, 'enSCPReplySrSio', 0, N'SIO 3 status: online (communication status 3).', N'{"SioNumber":3,"CommStatus":3,"CabinetTamperStatus":0,"PowerStatus":0}')
) AS m (N, ScpId, Drv, S, Kind, RT, RTN, P, Summary, Detail)
ORDER BY m.N;

-- ===== Transactions (source types: 1 host comm, 2 controller, 4 board comm, 7 input (MP), 8 relay (CP), 9 ACR,
-- 10 reader tamper, 11 door, 13 exit button). MP 4 = SIO 0 input 4 'Tamper'; CP 1 = SIO 0 relay 1 'Relay 2';
-- ACR 0 / 1 = Access point 1 / 2 entry, ACR 2 / 3 their exit readers (configuration v2).
INSERT INTO ControllerTransactions (ScpId, DriverScpNumber, TransactionSerial, OccurredAtUtc, ReceivedAtUtc, SourceType, SourceNumber, TransactionType, TransactionTypeName, TransactionCode, Detail)
SELECT @scp, 1, t.Serial, DATEADD(second, CAST(t.Occ * @f AS int), @t0), DATEADD(second, CAST(t.Rcv * @f AS int), @t0), t.SrcT, t.SrcN, t.TT, t.TTN, t.Code, N'{"mock":true,' + t.Body
FROM (VALUES
 (900001,  76,  76, 1, 0, 1, 'tranTypeSys', 3, N'"error_code":0,"current_primary_comm":3,"previous_primary_comm":2,"current_alternate_comm":0,"previous_alternate_comm":0}'),
 (900002,  76,  76, 4, 0, 2, 'tranTypeSioComm', 5, N'"comm_sts":3,"model":196,"revision":1,"ser_num":9900005,"nExtendedInfoValid":0,"mac_addr":"00068E012205"}'),
 (900003,  76,  76, 4, 1, 2, 'tranTypeSioComm', 5, N'"comm_sts":3,"model":194,"revision":2,"ser_num":5512001,"nExtendedInfoValid":0,"mac_addr":"000000000000"}'),
 (900004,  77,  77, 4, 2, 2, 'tranTypeSioComm', 5, N'"comm_sts":3,"model":193,"revision":2,"ser_num":5513001,"nExtendedInfoValid":0,"mac_addr":"000000000000"}'),
 (900005,  77,  77, 4, 3, 2, 'tranTypeSioComm', 5, N'"comm_sts":3,"model":193,"revision":2,"ser_num":5513002,"nExtendedInfoValid":0,"mac_addr":"000000000000"}'),
 (900006,  78,  78, 2, 0, 1, 'tranTypeSys', 5, N'"error_code":0}'),
 (900007,  78,  78, 2, 0, 1, 'tranTypeSys', 6, N'"error_code":0}'),
 -- card reads at Access point 1: raw (no format yet), not in card file, wrong facility, granted + used
 (900008, 120, 120, 9, 0, 3, 'tranTypeCardBin', 1, N'"bit_count":37,"bit_array":"A2C4E1B370"}'),
 (900009, 180, 180, 9, 0, 5, 'tranTypeCardFull', 5, N'"format_number":0,"facility_code":1234,"cardholder_id":56789,"issue_code":0,"floor_number":0,"encoded_card":"0000000000000000"}'),
 (900010, 240, 240, 9, 1, 5, 'tranTypeCardFull', 3, N'"format_number":0,"facility_code":777,"cardholder_id":10045,"issue_code":0,"floor_number":0,"encoded_card":"0000000000000000"}'),
 (900011, 300, 300, 9, 0, 6, 'tranTypeCardID', 13, N'"format_number":0,"cardholder_id":10045,"floor_number":0,"card_type_flags":0,"elev_cab":0}'),
 -- exit button at Access point 1
 (900012, 360, 360, 13, 0, 8, 'tranTypeREX', 9, N'"rex_number":0}'),
 (900013, 366, 366, 13, 0, 8, 'tranTypeREX', 3, N'"rex_number":0}'),
 -- door forced open at Access point 2, then secure
 (900014, 420, 420, 11, 1, 9, 'tranTypeCoSDoor', 4, N'"door_status":1,"ap_status":4,"ap_prior":0,"door_prior":0}'),
 (900015, 432, 432, 11, 1, 9, 'tranTypeCoSDoor', 3, N'"door_status":0,"ap_status":0,"ap_prior":4,"door_prior":1}'),
 -- door held open at Access point 1 (after the 300 s held time), then secure
 (900016, 480, 480, 11, 0, 9, 'tranTypeCoSDoor', 4, N'"door_status":1,"ap_status":16,"ap_prior":2,"door_prior":1}'),
 (900017, 540, 540, 11, 0, 9, 'tranTypeCoSDoor', 3, N'"door_status":0,"ap_status":0,"ap_prior":16,"door_prior":1}'),
 -- cabinet tamper input (monitor point 4) alarm then secure; relay 'Relay 2' (control point 1) on then off
 (900018, 570, 570, 7, 4, 7, 'tranTypeCoS', 4, N'"status":1,"old_sts":0}'),
 (900019, 590, 590, 7, 4, 7, 'tranTypeCoS', 3, N'"status":0,"old_sts":1}'),
 (900020, 600, 600, 4, 3, 2, 'tranTypeSioComm', 2, N'"comm_sts":2,"model":193,"revision":2,"ser_num":5513002,"nExtendedInfoValid":0,"mac_addr":"000000000000"}'),
 -- 900021-900022 missing (serial gap); buffered during the network drop and reported after it
 (900023, 960, 1083, 8, 1, 7, 'tranTypeCoS', 4, N'"status":1,"old_sts":0}'),
 (900024, 965, 1083, 8, 1, 7, 'tranTypeCoS', 3, N'"status":0,"old_sts":1}'),
 (900025, 1000, 1083, 10, 3, 7, 'tranTypeCoS', 1, N'"status":1,"old_sts":0}'),
 (900026, 1078, 1084, 1, 0, 1, 'tranTypeSys', 3, N'"error_code":0,"current_primary_comm":3,"previous_primary_comm":2,"current_alternate_comm":0,"previous_alternate_comm":0}'),
 (900027, 1190, 1190, 4, 3, 2, 'tranTypeSioComm', 5, N'"comm_sts":3,"model":193,"revision":2,"ser_num":5513002,"nExtendedInfoValid":0,"mac_addr":"000000000000"}'),
 (900028, 1500, 1500, 9, 1, 6, 'tranTypeCardID', 13, N'"format_number":0,"cardholder_id":10046,"floor_number":0,"card_type_flags":0,"elev_cab":0}')
) AS t (Serial, Occ, Rcv, SrcT, SrcN, TT, TTN, Code, Body)
ORDER BY t.Serial;

COMMIT;
SELECT (SELECT COUNT(*) FROM DriverMessages WHERE Summary LIKE N'[[]MOCK]%') AS MockMessages,
       (SELECT COUNT(*) FROM ControllerTransactions WHERE Detail LIKE N'{"mock":true%') AS MockTransactions;
