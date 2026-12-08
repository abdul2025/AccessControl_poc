# Step 9a: events and alarms (first slice of step 9)

> **2026-12-07:** items A and B and §3 (table, Gateway recorder, transaction body decoding) are replaced by
> `docs/plans/step-9a-part1-controller-activity-log.md`, **implemented**: every transaction is stored in
> `ControllerTransactions` and every other driver reply in `DriverMessages`. What remains here is **part 2**:
> classification, alarm severity and the Events page, built on those rows.

Proposed 2026-12-05. Closes gap 2 / R4 of `AccessControll_App_poc/HID-CONFIGURATION-REVIEW.md`: door forced / held
open, tamper, AC / battery fail and boards going offline reach the Gateway but only its log. Binding references:
`docs/PROJECT_SPEC.md` §3.5 (reply handling), §8.2 (transaction types; "unknown types are persisted raw and logged,
never dropped"), §7.4 (duplicate key after a 301 reset); SDK §11.10 (transaction bodies). Prerequisite for
`docs/plans/reinitialize-controller.md` (events must be stored before a 301 erases them).

## 1. What it delivers

| # | Piece | Users see |
|---|---|---|
| A | **`Events` table**: every transaction of every type, append-only | — |
| B | **Gateway `EventRecorder`** next to `CardReadRecorder` | — |
| C | **Events page** (`/Events`): live list, filters by controller, category, severity, time range | "Main door — forced open, 14:02:11" |
| D | **Active alarm count** in the layout header, linking to the Events page filtered on alarms | "3 alarms" from every page |

Not in this slice: acknowledge / clear alarms, operator notes, notifications (e-mail, sound), event export, retention
/ purge. The table is shaped so acknowledgement only adds columns later.

## 2. Key decisions

1. **Store everything, classify on write.** Every `TransactionReply` becomes one row, card transactions included (they
   stay in `CardReads` too — that page is for format discovery). Unknown type / code → category `Other`, severity
   `Info`, raw values kept (spec §8.2).
2. **Duplicate key `(ScpId, TransactionSerial, OccurredAtUtc)`**, the same as `CardReads` (spec §3.5, §7.4): 303 −2
   replays from the last reported transaction, and serials restart after a 301.
3. **Classification lives in Application** (`EventClassifier`), a pure table from `(type, code, status byte)` to
   category + severity + text, so the Web can re-describe stored rows after the table improves. Codes are taken from
   SDK §11.10 and HID's AeroChat sample (`Description.cs`), the same sources as `HardwareStatusText`, which is reused
   for the TypeSioComm, TypeCoS and TypeCoSDoor wording. No code meaning is guessed: an entry not found in those
   sources stays `Other` with its raw numbers.

   | Category | Types (spec §8.2) | Severity |
   |---|---|---|
   | Door alarm | 9 TypeCoSDoor — forced open (ap_status 0x04), held open (0x10) | Alarm; the matching "normal" report → Info (restored) |
   | Enclosure & power | 7 TypeCoS on a monitor point whose role is Tamper / AC fail / Battery fail | Alarm when active, Info when restored |
   | Point change | 7 TypeCoS on any other monitor point, reader tamper | Warning (reader tamper) / Info |
   | Board / reader comms | 2 TypeSioComm, reader offline in 7:x | Warning when offline, Info when back |
   | Access | 5 / 6 (+ 52 / 64-bit variants) granted / denied, 3 raw / invalid format | Info (granted), Warning (denied) |
   | Exit / host unlock | 8 TypeRex | Info |
   | Controller | 1 TypeSys, 12 TypeActivate, 126 TypeAscii | Info |
   | Other | anything else | Info |

4. **The source is resolved to a name on write**, from the controller's **applied** configuration snapshot (what the
   controller really runs): ACR → door name, monitor point → input name + role, SIO → board name, reader → reader name.
   Stored as `SourceName` text so the event stays readable after the door is renamed or removed. No applied version
   → raw `"MP 12"` style name.
5. **"Active alarm" is derived, not stored**: an alarm source whose latest event is an alarm (not followed by its
   restored event). One indexed query per page load; no state table to keep in sync.
6. **The Gateway writes, the Web reads** (spec §3: Web ↔ Gateway via SQL only). Saves run on a background task as in
   `CardReadRecorder`, so the reply loop never waits for SQL (§3.5 rule 3).

## 3. Missing decode work (Infrastructure.Aero)

`TransactionReply` carries type, code and source, plus card data for card types. Alarm classification also needs the
type-specific body:

- TypeCoS: the status byte (state bits 0–2, offline 0x08, masked 0x10 …, as already read in `HardwareStatusText`);
- TypeCoSDoor: the access-point status byte (forced 0x04, held 0x10);
- TypeAscii: the text.

Add an optional `TransactionDetail` record to `TransactionReply`, filled by `AeroReplyMapper` from `message.tran`.
**The wrapper field names are read from `HIDAeroWrap64.dll` / HID's C# sample before coding**, not assumed.

## 4. Changes by layer

| Layer | Change |
|---|---|
| Domain | `Event` entity (append-only, no soft delete / concurrency token): ScpId, TransactionSerial, OccurredAtUtc, ReceivedAtUtc, TransactionType, TransactionCode, SourceType, SourceNumber, SourceName, Category, Severity, StatusByte?, Text?, raw detail JSON?. Enums `EventCategory`, `EventSeverity`. |
| Application | `Features/Events`: `IEventService` (record, list with filters + paging, active alarm count), `IEventRepository` port, DTOs, `EventClassifier`. |
| Infrastructure | `EventRecord` + configuration (unique index above; index `(ScpId, OccurredAtUtc DESC)`, `(Severity, OccurredAtUtc)`), `EventRepository` (insert ignores duplicate-key violations), migration `AddEvents`. Source-name lookup reads the applied snapshot. |
| Infrastructure.Aero | `TransactionDetail` mapping (§3). |
| Gateway | `EventRecorder.OnTransaction`, called from `ReplyProcessingService` next to `cardReads.OnTransaction`. |
| Web | `Features/Events` (controller, view models, `Index.cshtml`, `_EventList.cshtml` refreshed by `live-refresh.js`); alarm badge in `Shared/Views/_Layout.cshtml` (view component); nav link. |

## 5. Build order (each ends testable)

1. Decode the transaction body (§3), checked with logged replies from the probe or the bench.
2. Domain + persistence + migration; `EventClassifier` checked with a scratch console against SDK examples.
3. Gateway `EventRecorder`; check rows appear for every transaction in the Gateway log.
4. Events page + alarm badge.
5. Spec: step 9 row in §3 "9a ✅ code", §8.2 points to this plan.

## 6. Bench checks (add to spec §12 when implemented)

1. Open the door without a card → 9:x forced open → Alarm on the page; close it → restored.
2. Hold the door open past `dc_held` → held open alarm.
3. Open the enclosure (monitored Tamper) → Enclosure alarm (also answers review §6 question 1: NO or NC).
4. Disconnect an external board → board offline warning; reconnect → back online.
5. Unplug the Gateway's network for a minute, reconnect → replayed transactions are not duplicated.
6. Daily 302 → check that a clock change does not show as an alarm (review §6 question 3).
