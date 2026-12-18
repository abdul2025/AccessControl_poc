# Step 9a part 1: controller activity log (every transaction and every driver message saved)

> **Removed 2026-12-18** (tables, Gateway recorder / writer, Activity page; migration `RemoveCardReadsActivityAndSimulation`). Replies go to the Gateway log only until step 9 stores transactions again. Kept as a record; see spec §3.5 rule 4.

Proposed 2026-12-07, approved and **implemented 2026-12-07** (code done, bench pending; §9 lists what differs from
this plan). Replaces items A and B and §3 of
`docs/plans/step-9a-events-and-alarms.md` (table, Gateway recorder, transaction body decoding) and widens them: not
only transactions but **every reply the HID driver hands the Gateway** is saved. Classification, alarm severity and
the Events page of step 9a stay for part 2; this part adds a first, plain viewer.

Binding references: `docs/PROJECT_SPEC.md` §3.5 (reply handling: the reply loop never waits for SQL), §8.1 (message
loop: transactions persisted, last serial per controller, 303 to resume), §8.2 ("unknown types are persisted raw and
logged, never dropped"), §5.3 (303 −2 after the first apply run); SDK Specification PLT-04238 B.5 §11.2 (transaction
reporting), §11.8 (command 303), §11.10 (transaction bodies), §11.14 (transaction log status), driver debug functions
(`scpDebugSetFile`); wrapper `HIDAeroWrap64.dll` 4.7.1.32 (SDK package 4.7.1.41) (field names below were read from the assembly by
reflection on 2026-12-07). The SDK specification is HID confidential: this plan cites it by section and uses its field
names only.

There is **no hardware yet** (2026-12-07): everything here is verified by build, migration review and a Gateway start /
stop; the end-to-end checks wait for the bench (§7).

## 1. Why: what is kept today (audit 2026-12-07)

The wrapper defines 57 reply types (`enSCPReplyType`). `ReplyProcessingService.Handle` treats them as follows:

| Driver reply | Saved today | Shown today |
|---|---|---|
| Driver start, version, heartbeat, listening IPs | latest only (`GatewayDriverStates`) | Gateway driver page |
| 2 CommStatus (controller online / offline) | current state only (`ScpConnectionStates`) — no history | workspace header, Details |
| 4 IDReport | latest only; TLS status, DIP switches, card counts **log only** | Available controllers, Details |
| 15 CmndStatus (with NAK) | for apply runs (`ScpApplyResults`) and Web commands (`ControllerCommands`); **log only** for the Gateway's own commands (1107, 1105, 1116, 302, 318, 303, 404, 407, 1851–1853, 211) | Review & publish, Readers |
| 3 NAK on its own | **log only** | — |
| 6 TranStatus | **not decoded**, Debug log only | — |
| 7 Transaction | card types only (`CardReads`); every other type **log only** | Card reads |
| 9 / 12 SIO / ACR status | latest only (`ScpHardwareStates`) | Live status |
| 1851 / 20 memory read, structure status | **log only** | — |
| every other type | **Debug log only** (`OtherReply`) | — |

The log itself is not kept: the console shows Warning and above only (`appsettings.json` `Console:LogLevel:Default`),
a Windows service writes only Warning and above to the Event Log (.NET default), there is no log file, and HID's
driver debug file is off (`Aero:DebugFilePath` empty).

## 2. What it delivers

| # | Piece | Result |
|---|---|---|
| A | **`ControllerTransactions` table** | every transaction of all 32 wrapper types, with its type-specific body |
| B | **`DriverMessages` table** | every other driver reply (all 56 other reply types), plus the Gateway's own driver events: driver started / stopped, command unanswered |
| C | **One queue, one writer** in the Gateway | a 50,000-event backlog after a reconnect never slows the reply loop or floods SQL; nothing is lost while SQL is down |
| D | **HID driver debug file** in development / sandbox | the driver's own record of every command and its pass / fail |
| E | **Activity page** (`/Activity`) with two tabs, and a recent list on the Gateway driver page | the saved rows, filtered by controller, time and type |

Rule after this part: **every reply from the driver lands in exactly one of the two tables.** Existing tables
(`CardReads`, `ScpHardwareStates`, `ScpConnectionStates`, `ScpApplyResults`, `ControllerCommands`) keep working
unchanged; they hold *current state* or feature data, the new tables hold *history*.

Acceptance criteria:

1. Every `TransactionReply` becomes one `ControllerTransactions` row, unknown types included (body stored when the
   wrapper has one for that type, otherwise empty — never dropped).
2. Every other `AeroReply` becomes one `DriverMessages` row with its reply type number and name, a one-line summary
   (the same text the Gateway logs) and the decoded fields as JSON.
3. A transaction re-reported after a reconnect (303 −2) does not create a second row.
4. A transaction or message is attributed to the controller record it came from even if the controller goes offline
   before the row is written.
5. With SQL unavailable, rows wait in memory and are written when SQL is back; on Gateway stop, rows that could not be
   written are logged (count, controllers, serial range) at Error.
6. The Card reads page, Live status, Review & publish and the reader-linking commands behave as before.
7. The Activity page lists both tables newest first with filters; the Gateway driver page shows the latest messages.

Non-goals (part 2 or later): readable text and severity per transaction code, alarms and the header alarm count,
acknowledging alarms, retention / purge, export, a Gateway log file (needs a logging package — separate decision).

## 3. Design

### 3.1 `ControllerTransactions`

| Column | Type | Notes |
|---|---|---|
| `Id` | bigint identity | |
| `ScpId` | uniqueidentifier, **nullable**, FK `Scps` (restrict) | resolved when the transaction **arrives** (§3.4); null only if the driver SCP ID is not an accepted controller |
| `DriverScpNumber` | int | `message.SCPId` as reported, always kept |
| `TransactionSerial` | int | `tran.ser_num` |
| `OccurredAtUtc` | datetimeoffset | `tran.time` (controller clock) |
| `ReceivedAtUtc` | datetimeoffset | Gateway clock |
| `SourceType`, `SourceNumber` | smallint | `tran.source_type`, `tran.source_number` |
| `TransactionType`, `TransactionCode` | smallint | `tran.tran_type`, `tran.tran_code` |
| `Detail` | nvarchar(max), null | the type's body as JSON, wrapper field names (§3.3) |

Indexes: unique `(ScpId, TransactionSerial, OccurredAtUtc)` **filtered `WHERE ScpId IS NOT NULL`** — the same key as
`CardReads` (serials restart after a 301, so the time is part of it); `(ScpId, OccurredAtUtc DESC)` and
`(TransactionType, OccurredAtUtc DESC)` for the page. The filter matters: an unfiltered SQL Server unique index allows
one NULL per key, so a second unattributed row with the same serial and time would make the whole batch fail. Rows with
a null `ScpId` are deduplicated in code on `(DriverScpNumber, TransactionSerial, OccurredAtUtc)`.

### 3.2 `DriverMessages`

| Column | Type | Notes |
|---|---|---|
| `Id` | bigint identity | |
| `ScpId` | uniqueidentifier, nullable, FK `Scps` | null for driver-level rows and for controllers not accepted (unknown serial) |
| `DriverScpNumber` | int, nullable | null for driver-level rows |
| `ReceivedAtUtc` | datetimeoffset | |
| `Kind` | smallint enum `DriverMessageKind` | `Connection`, `IdReport`, `CommandStatus`, `Nak`, `TransactionLogStatus`, `StatusReply`, `MemoryData`, `CommandUnanswered`, `DriverLifecycle`, `Other` |
| `ReplyType` | int, nullable | `enSCPReplyType` number; null for Gateway-generated rows (unanswered, driver started / stopped) |
| `ReplyTypeName` | nvarchar(60), nullable | enum name from the wrapper (`enSCPReplyCmndStatus` …), so unknown types are still identifiable |
| `IsProblem` | bit | true for: offline, NAK, command status not OK, command unanswered — the page's "problems only" filter |
| `Summary` | nvarchar(500) | the same sentence the Gateway logs today |
| `Detail` | nvarchar(max), null | decoded fields as JSON |

Indexes: `(ScpId, ReceivedAtUtc DESC)`, `(IsProblem, ReceivedAtUtc DESC)`. No deduplication: messages have no serial.

What goes in, per reply (field names from the wrapper):

| Reply | Kind | Detail |
|---|---|---|
| 2 CommStatus | Connection | `nChannelId`, `status` (+ name), `error_code` (+ name), primary comm current / previous, new session yes / no |
| 4 IDReport | IdReport | **all** `IdReportReply` fields (serial, device, firmware, MAC, programmed SCP ID, cards stored / capacity, DIP power-up / current, TLS status, firmware advisory, OEM code, clock offset) |
| 15 CmndStatus | CommandStatus | tag, status (+ name), NAK reason / description when present, the command it answers when the Gateway posted it (`PendingCommandRegistry`) |
| 3 NAK | Nak | reason (+ name), data, description code, first 20 command bytes (hex) |
| 6 TranStatus | TransactionLogStatus | `capacity`, `oldest`, `last_rprtd`, `last_loggd`, `disabled` — **new decoding** in `AeroReplyMapper` |
| 9 SrSio, 12 SrAcr | StatusReply | the decoded `SioStatusReply` / `AcrStatusReply` |
| 1851, 20 | MemoryData | offset / size / hex data; structure list |
| any other type | Other | reply type number and name only (the wrapper body is not decoded until a type is needed) |
| — (Gateway) | CommandUnanswered | command, tag, timeout — from `SweepUnansweredCommandsAsync` |
| — (Gateway) | DriverLifecycle | driver started (file + DLL version, listener channel / port) and stopped — from `DriverLifetimeService` |

Volume note: status replies (9 / 12) follow every hardware-changing transaction, debounced 2 s per controller
(`HardwareStatusService.RefreshDebounce`). They are kept (the user asked for nothing to be missing); the page hides
`StatusReply` by default.

### 3.3 Transaction body → JSON (Infrastructure.Aero)

`SCPReplyMessage.tran` has one body field per type. A fixed table picks the field from `tran_type`; a small converter
writes that object's public fields as JSON (char[] → text up to the first NUL, byte[] → hex, numbers as numbers;
field lists cached per body type). The table, from the wrapper's `tranType` enum and SDK §11.10:

| Type | Field | Type | Field | Type | Field |
|---|---|---|---|---|---|
| 1 | `sys_comm` for codes 2–3, else `sys` (SDK §11.10.2) | 12 | `act` | 27 | `file_download` |
| 2 | `s_comm` | 13 | `acr` | 28 | `batch_report` |
| 3 | `c_bin` | 14 | `mpg` | 29 | `elev_access` |
| 4 | `c_bcd` | 15 | `area` | 37 | `c_fulli64` |
| 5 | `c_full` | 19 | `c_uselimit` | 38 | `c_idi64` |
| 6 | `c_id` | 20 | `web_activity` | 53 | `c_fulli64i32` |
| 7 | `cos` | 21 | `c_fulldbl` | 64 | `extfeat_stls` |
| 8 | `rex` | 22 | `c_iddbl` | 65 | `extfeat_cos` |
| 9 | `door` | 24 | `oper_mode` | 126 | `t_diag` |
| 10 | `proc` | 25 | `oal` | 127 | `s_diag` |
| 11 | `usrcmd` | 26 | `floor` | other | none (row still stored) |

`TransactionReply` gains `string? DetailJson`; `CardData` stays as is for the Card reads page.

### 3.4 Attributing rows to a controller

`ActivityRecorder` (Gateway, singleton) keeps a map driver SCP ID → (`ScpId`, SCP number), set from
`ControllerProvisioningService` when a controller is accepted (the same point that calls `configurationApply.OnAccepted`)
and removed on connection lost **after** the CommStatus row has been captured. Transactions only arrive after 303,
which follows acceptance, so the map is always filled in time. The `ScpId` is stamped on the item when it is
**queued**, so a later disconnect cannot lose it. ID reports of unknown controllers are stored with a null `ScpId` and
their `DriverScpNumber`.

### 3.5 Queue and writer

- `ActivityRecorder.Enqueue(...)` writes to an unbounded `Channel<ActivityItem>` — never blocks the reply loop
  (spec §3.5 rule 3). A full backlog (≈ 50,000 transactions × a few hundred bytes) is a few tens of MB.
- `ActivityWriterService` (BackgroundService) reads in batches of up to 500 items, one scope per batch, calls
  `IControllerActivityService.RecordAsync(batch)`; the repository loads the keys of that batch's transactions that
  already exist, inserts the rest and the messages in one `SaveChanges`.
- SQL failure: the batch is kept and retried with back-off (1 s doubling to 60 s), logged at Warning each time; the
  queue keeps growing in memory meanwhile.
- Stop: drains for up to the host shutdown timeout; what is left is logged at Error (count per controller, first /
  last serial).
- `CardReadRecorder` and its `Task.Run` per read stay unchanged in this part (moving it onto the queue is a later
  clean-up).

### 3.6 HID driver debug file

Development / sandbox only: `appsettings.Development.json` sets `Aero:DebugFilePath` to `logs/aero-driver-debug.log`.
`AeroDriver.Start` resolves a relative path against `AppContext.BaseDirectory` and creates the folder (a Windows
service's working directory is System32, so a relative path must not reach the native driver). `*.log` is already in
`.gitignore`. The SDK says the driver **appends** to this file, so it must not be left on in production; production
keeps it empty.

### 3.7 Pages (after A–C work)

- **Activity** (`Features/ControllerActivity`, nav link "Activity"): two tabs, *Transactions* and *Driver & controller messages*;
  filters controller, from / to, type (transaction type or message kind), "problems only"; newest first, paged (50);
  each row expands to its `Detail` JSON. Transactions show `[type:code]` plus the wrapper type name (`tranTypeCoSDoor`)
  — readable text comes in part 2. Times shown in local time with UTC on hover, as elsewhere (`AuditDisplay`).
- **Gateway driver page** (`/DriverSettings`): a "Latest driver messages" panel (last 20 `DriverMessages`, link to the
  Activity page).
- **Controller workspace → Live status**: a link "Activity of this controller" (Activity page filtered on it).

## 4. Changes by layer

| Layer | Files | Change |
|---|---|---|
| Domain | `Enums/ControllerActivity/DriverMessageKind.cs` | the enum (persisted as smallint) |
| Infrastructure.Aero | `Messages/AeroReply.cs`, `AeroReplyMapper.cs`, new `TransactionDetailMapper.cs`, `ReplyDetailJson.cs` | `DetailJson` on `TransactionReply`; new `TransactionLogStatusReply` (6); reply type name on `OtherReply`; JSON of the other replies |
| Infrastructure.Aero | `Driver/AeroDriver.cs` | debug-file path resolution (§3.6) |
| Application | `Features/ControllerActivity/` (`DTOs`, `Interfaces/IControllerActivityService`, `Ports/IControllerActivityRepository`, `ControllerActivityService`) | record batch; list transactions / messages with filters and paging; latest messages |
| Infrastructure | `Persistence/Features/ControllerActivity/` (`ControllerTransactionRecord`, `DriverMessageRecord`, configurations, `ControllerActivityRepository`) | persistence-only records (FEATURE-PATTERN: not domain entities); migration `AddControllerActivityLog` |
| Gateway | `Services/ActivityRecorder.cs`, `Services/ActivityWriterService.cs`; `ReplyProcessingService`, `ControllerProvisioningService`, `DriverLifetimeService`, `Program.cs` | enqueue every reply; controller map; lifecycle rows; registrations |
| Gateway | `appsettings.Development.json` | `Aero:DebugFilePath` |
| Web | `Features/ControllerActivity/` (controller, view models, `Index.cshtml`, `_TransactionList.cshtml`, `_MessageList.cshtml`); `DriverSettings/Views/Index.cshtml`; `Scps/Views/_WsStatus.cshtml`; `Shared/Views/_Layout.cshtml` nav | pages (§3.7) |
| Docs | `docs/PROJECT_SPEC.md` §3.6 (step 9 row), §8.1, §8.2, §12 open items; `step-9a-events-and-alarms.md` (points here for A, B, §3) | spec in the same change |

## 5. Build order (each step ends with a Release build)

1. **Decode** (Infrastructure.Aero): `TransactionDetailMapper`, `DetailJson`, `TransactionLogStatusReply`, reply JSON,
   reply type names. Check: build; review the type → field table against the wrapper once more.
2. **Persist** (Domain enum, Application feature, Infrastructure records + repository + migration). Check: build;
   read the generated migration (two tables, FKs restrict, the indexes above, nothing else changed); apply it to
   `AccessControl_poc`; check the tables in SQL Server.
3. **Record** (Gateway): `ActivityRecorder`, `ActivityWriterService`, calls from the four services, driver lifecycle
   rows. Check: build; start the Gateway → a *driver started* row; stop it → a *driver stopped* row; stop SQL Server
   briefly while the Gateway runs and confirm the retry warnings and a clean recovery.
4. **Debug file**: check `logs/aero-driver-debug.log` is created next to the Gateway on start (development).
5. **Pages**: Activity page, Gateway driver panel, workspace link. Check: the pages load with the lifecycle rows;
   filters and paging work; empty states read sensibly.
6. **Spec and plans** updated (§4 Docs row).

## 6. Verification without hardware (what can honestly be checked)

- Release `dotnet build`: 0 errors.
- Migration review and apply.
- Gateway start / stop rows, SQL outage retry, debug file created.
- Activity page and Gateway driver panel render the stored rows.
- **Not checkable yet:** any transaction or controller reply (none can arrive without a controller). Not claimed.

## 7. Bench checks (to add to spec §12)

1. Controller connects → Connection (online) + IdReport rows with every field; command statuses of 1107 / 1105 / 1116
   / 302 / 303 present.
2. Card read, exit button, door forced, door held open → one `ControllerTransactions` row each, body JSON present
   (`door.ap_status` 0x04 / 0x10 for forced / held).
3. Board disconnected / reconnected → 2:x transactions and SIO status messages.
4. Gateway network unplugged 5 minutes while events happen, then restored → backlog stored once, no duplicates;
   Connection offline / online rows.
5. SQL Server stopped 1 minute during traffic → no rows lost after it returns.
6. Send 402 (or read the 6 TranStatus that follows 303) → `last_rprtd` / `last_loggd` match the newest stored serial
   — input for the open item below.
7. Driver debug file shows the same commands and pass / fail as the `CommandStatus` rows.

## 8. Risks, assumptions, open decisions

1. **Recovery from our own last serial (open, bench).** SDK §11.2 / §11.8: 303 can restart reporting from a given
   transaction index. Whether that index is the transaction serial is not stated; part 1 keeps `-2` and logs a
   Warning when a controller's serials jump (gap). Decide after bench check 6.
2. **Volume and retention.** Both tables only grow (status replies and OK command statuses are frequent). No purge in
   this part; a retention rule is a later decision.
3. **Detail JSON is HID's raw fields**, not readable text; part 2 adds classification (step 9a §2.3).
4. **Card data appears twice** (`CardReads` and the transaction `Detail`): accepted; `CardReads` remains the format
   discovery page.
5. **Gateway log file** (Information level, rotating) is not part of this plan: it needs a logging package
   (e.g. Serilog) — separate decision.
6. **Assumption:** the wrapper fills only the body field of the reported type (the existing card mapping already
   relies on null checks); the converter writes only that one field and tolerates nulls.

## 9. As implemented (2026-12-07)

Differences from the plan above, all within its scope:

1. **Feature name** `ControllerActivity` in every project (Domain `Enums/ControllerActivity`, Application,
   Infrastructure, Web `Features/ControllerActivity`), not `Activity`; the page is `/ControllerActivity`, nav label
   "Activity".
2. **Indexes** are `(ScpId, Id)`, `(TransactionType, Id)`, `(IsProblem, Id)`, `(Kind, Id)` instead of
   `OccurredAtUtc DESC`: pages list newest first by `Id` (insertion order), which does not depend on the controller
   clock. The filtered unique index `(ScpId, TransactionSerial, OccurredAtUtc)` is as planned.
3. `DriverMessageKind` has 12 values: the planned ones plus `Provisioning` (acceptance decisions and 318) and
   `TransactionGap` (serial jump: a problem row as well as the Warning log).
4. `ControllerTransactions.TransactionTypeName` (the wrapper's `tranType` name) is stored with each row, so the type
   filter shows names without a lookup table.
5. Times on the pages are UTC, like every other page.
6. The Activity page lists 50 rows a page (max 200). Only page 1 refreshes itself, and `live-refresh.js` now skips a
   refresh while a `<details>` in the region is open (this applies to every live page).
7. The Gateway driver panel shows the newest 15 messages (status replies left out) with links to *All activity*,
   *Problems only* and *Transactions*. The controller workspace's Live status view links to both tabs, filtered to that
   controller.
8. The driver debug file is `logs/aero-driver-debug.txt` next to the Gateway binaries (Development settings only). The
   driver opens `<name>.txt` and `<name>c.txt` whatever extension is given, so a `.txt` name avoids a misleading
   path in the *driver started* row. The driver appends to it: development and sandbox only.
9. **Readable sources (added 2026-12-07, after review).** Each transaction row shows its source by name, read back
   through the controller's configuration version published when the row was received (shown as "v2"):
   - monitor point → input, control point → relay (`ScpPointNumbering`, the rule the compiler now also uses);
   - ACR → access point, entry or exit;
   - SIO → board.

   Type 7 codes show their meaning: Secure / Alarm / Fault…, or Relay on / off for a relay (HID Getting Started Guide
   v1.2 code table). A **Source** filter groups the source types: controller, I/O boards, inputs, relays, access
   points, other. `TransactionSources` copies the wrapper's `tranSrc` values, because the Web cannot reference the
   wrapper. Nothing is stored and there is no migration.

   Labels can be wrong for a row received after a publish but before the Gateway applied it.

   Alongside it, the Commands page and the workspace's publish checks say so when a version has **no monitor point
   (113)**: no input outside the access points is ticked Monitored, so the controller reports no input change.

Verified 2026-12-07 without hardware:

- Release build of the solution: 0 warnings, 0 errors.
- Migration `20261207102742_AddControllerActivityLog` applied to `AccessControl_poc`.
- Gateway run on port 3002 → *driver started* row; Ctrl+C → *driver stopped (203)* row; debug file written.
- Web: `/ControllerActivity` (both tabs, filters, page 2, `List`), the `/DriverSettings` panel and the workspace links
  return 200 and show the stored rows.
- One temporary `[9:1]` transaction row rendered with its detail and in the type filter, then deleted.
- Sources (item 9): four temporary rows rendered against version 2, then deleted. Each name matched v2's 113 / 114 / 115
  command list:
  - monitor point 11 → "SIO 1 'SIO 1', input 4 'IN 5'" (Alarm);
  - control point 5 → "SIO 1 relay 1 'Relay 2'" (Relay on);
  - door source ACR 2 → "'Access point 1' (ACR 2, exit)";
  - board tamper #1 → "SIO 1".

  Each Source filter returned only its row. The Commands page for v2 shows the "No monitor points (113)" note.

Not verified: any real controller reply, the SQL-outage retry, the drain on stop with queued rows.
