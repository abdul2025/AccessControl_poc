# Controller memory allocation (1107 / 1105) chosen at creation, locked at first connection

Proposed 2026-12-05 (user). Binding references: `docs/PROJECT_SPEC.md` §3.7 rule 4a ("set once at creation; changing
them is a separate Re-initialize action"), §5.3 (acceptance sequence), §6.3 (POC values); spec §3 step 2 ("events /
cards / levels display-only … until card-size limits are validated"); SDK PLT-04238 §3.7 (1107: sent on the first
configuration and after a reset; allocation changes need a reset), §10.2 (sizing the cardholder database), §10.3
(1105), §5.15 (301); HID Getting Started ch. 04 (choose the 1105 fields, size them with the calculator: 72 bytes →
233,016 cards on an X1100); HID Card Size Calculator 1.0.0.6 (`HID Doc/Extracted/Tools/Tools/`). Related:
`docs/plans/reinitialize-controller.md` (the only way to change the allocation after the lock).

## 1. Why now

Spec step 2 kept events, cards and levels per card display-only until the card record size was validated. It is:
our 1105 is HID's Getting Started example field for field, the SDK §10.2 sizing gives **72 bytes** (9 basic + 4 card
ID + 32 levels + 2 PIN + 1 issue code + 1 anti-passback location + 4 + 4 dates + 1 user level + 2 use limit + 5 timed
anti-passback + 4 exception list = 69, rounded to 72), and HID's calculator gives **233,016 cards** per X1100 for it.
100,000 cards use 43 %. The allocation can now be chosen per controller, with these values as defaults.

## 2. What it delivers

- On **Add controller** (and on its edit form **until the controller first connects**), a collapsed
  *Memory allocation (1107 / 1105)* section, pre-filled with HID's advised values (§3 group A), with a live result:
  "Card record 72 bytes · up to 233,016 cards · 100,000 allocated (43 %)".
- After the **first acceptance** the section is read-only with the note "Set on the controller; changing it needs
  Re-initialize (erases the controller)".
- The controller page shows the full 1107 / 1105 values (read-only), including the card record layout, and the same
  capacity result.

## 3. Key decisions

1. **Lock at the first acceptance, not the first publish.** 1107 / 1105 are not part of a published version: the
   Gateway sends them on every connection, when it accepts the controller, from the controller record (§5.3). Once the
   X1100 has accepted a 1107 it has laid out its memory; a different 1107 afterwards needs 301 (SDK §3.7, §5.15).
   The lock uses the existing `ScpConnectionStates.MatchedAtUtc` (set when the Gateway first matches the serial and
   proceeds with 1107 / 1105; it already locks the serial, spec §3.7 rule 4). To check while building: whether an IP
   Server controller (no serial on its record) also gets `MatchedAtUtc`; if not, the Gateway stamps the same lock
   timestamp at its first acceptance (one timestamp for both modes).
2. **Three groups of fields**, not everything the calculator shows:

   | Group | Fields | At creation |
   |---|---|---|
   | **A. Capacities** | 1107: `nTransactions` (events), `nSio`, `nMp`, `nCp`, `nAcr`, `nAlvl` (access levels), `nTz` (schedules), `nHol` (holidays), `nTrgr`, `nProc` · 1105: `nCards`, `nAlvl` (levels per card) | **Editable**, defaults = spec §6.3 |
   | **B. Card record layout** | 1105: card-ID size and PIN digits (`nPinDigits` 68), issue code, activation / deactivation dates, anti-passback location, use limit, timed anti-passback, user level, vacation, upgrade, precision-access time zones, exception list, free-form block | **Read-only (fixed in code).** They define the record the app sends for every card (5304, step 5–8 part 3) and the 4-byte card number limit (`WiegandLayout.MaxCardNumberBits`); a per-controller layout would need a per-controller card sync. Each field opens only when a feature needs it (e.g. vacation dates), with the card sync changed in the same step. |
   | **C. Fixed or derived** | GMT offset (from the site time zone; already chosen at creation), `nDstID` 0, `nMsp1Port` 3 (hardware), `nOperModes` 1, `nMpg` 0, `nAuthModType` 0, `nTranLimit` 10000, timeouts | Not inputs |

3. **Defaults** = today's values (spec §6.3), which are HID's advice: 60,000 events (SDK §3.7: at least 60,000 to use
   the most memory), the X1100 maximums for SIOs / inputs / outputs / access points (32 / 615 / 388 / 64), 255 access
   levels, 255 schedules, 100 holidays, 1000 triggers and procedures, 100,000 cards, 32 levels per card.
4. **Checks** (Domain, `ScpAllocation.Validate`, also run by the Web form):
   - each 1107 capacity within the SDK / X1100 maximum (§3.7 and the controller model in `HardwareCatalog`);
   - events ≥ 60,000 (warning below, not an error: HID allows less);
   - **cards ≤ the model's card capacity for this record size** (decision 5);
   - each capacity ≥ what the draft configuration already uses (boards, inputs, relays, access points incl. paired
     exit ACRs);
   - access levels per card ≤ access levels.
5. **The calculator is built in.** `CardRecordSize` (Domain/Catalog) implements SDK §10.2 for our layout (group B
   values + levels per card + the 1107 access-level count, which decides 1 or 2 bytes per level), rounded up to 4
   bytes. **Card memory per model**: HID's result 233,016 × 72 = 16,777,152 bytes, the largest multiple of 72 within
   16 MiB, so the X1100 card memory is taken as **16,777,216 bytes** (16 MiB) — **confirmed once by running the
   calculator with a second record size** (e.g. 64 levels per card) before relying on it; until then the check uses
   the HID-documented 233,016 at 72 bytes and scales by record size. X1100C: own entry once open item 19 is answered.
6. **Everything that compared with constants uses the controller's values**: the acceptance (1107 / 1105 built from
   the record — already the case for events, cards, levels per card, GMT offset), the apply engine's 1853 check
   (`ProvisioningCommands` today compares with `ControllerAllocationDefaults`), and number allocation in the compiler
   / domain (access points, levels, schedules).
7. **Snapshot and hash unchanged for existing versions.** The published snapshot already carries `SnapshotAllocation`
   (events, cards, levels per card, GMT offset). New capacity fields are added as optional fields written only when
   they differ from the default, so versions published earlier keep their JSON and hash (same pattern as card formats).
8. **Existing controllers** keep the defaults (migration fills the new columns with today's values).

## 4. Changes by layer

| Layer | Change |
|---|---|
| Domain | `ScpAllocation` gains the group A fields (with `Default`), `Validate(model, usage)`; `CardRecordLayout` (group B values, today's constants moved from `ControllerAllocationDefaults`); `CardRecordSize.Calculate(layout, levelsPerCard, accessLevels)` and `CardCapacity.For(model, recordSize)`; `Scp.ChangeAllocation(...)` refused once the controller is locked. |
| Application | Create / update DTOs carry the allocation; `ScpService` rejects a change after the lock (`ScpErrors.AllocationLocked`); `ScpDto` exposes `AllocationLocked`, record size and card capacity. |
| Infrastructure | Columns `Allocation_*` for the new capacities (complex property, as today), migration `AddAllocationCapacities` with today's values as column defaults; repository reads the lock from `ScpConnectionStates`. |
| Infrastructure.Aero | `ControllerSessionCommands.DeviceSpecification` / `AccessDatabaseSpecification` take the full allocation; `ProvisioningCommands` 1853 check uses the controller's allocation; `ControllerAllocationDefaults` keeps only group C. |
| Gateway | The acceptance input (`ScpProvisioningRepository`) carries the full allocation; the IP Server acceptance stamps the same lock timestamp. |
| Web | `_ScpForm.cshtml`: collapsed *Memory allocation* section (group A inputs, group B read-only list, live capacity line — computed server-side on post and by a small script while typing); `_ScpAllocation.cshtml` shows all values + capacity; locked state text. |

## 5. Build order

1. `CardRecordSize` + `CardCapacity` with a scratch check: our layout → 72 bytes / 233,016 cards; the SDK §10.2
   example → 60 bytes.
2. Bench / desk: run the calculator once with 64 levels per card (and 1 level) to confirm the 16 MiB card memory.
3. Domain + persistence + migration; Aero and Gateway use the stored allocation (1107 / 1105 strings for an existing
   controller must stay identical — check on the Commands page).
4. Web form, read-only view, lock.
5. Spec: §3.7 rule 4a (lock = first acceptance), §6.3 (editable group A, fixed group B with the 72-byte / 233,016
   result, R9 of the configuration review closed), step 2 row.

## 6. Open questions

1. Card memory for the X1100 (decision 5) — one calculator run.
2. Is there an X1100 maximum for `nTransactions`? The calculator's history raised its limit (1.0.0.6); the SDK gives
   only the advice (≥ 60,000). Until known, the form allows 60,000–250,000 with the default 60,000.
3. Does a smaller `nSio` / `nMp` / `nCp` / `nAcr` than the maximum free memory for events or cards on the X1100? If
   not (likely separate memory areas, per SDK 1853 / memory status replies), there is no reason to offer less than
   the maximum and those four become group C.
