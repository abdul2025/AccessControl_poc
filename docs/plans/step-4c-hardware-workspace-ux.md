# Step 4c — Hardware workspace UX (controller, SIO, readers, doors, enclosure & power, inputs & relays, monitoring)

> Status: **implemented 2026-11-30 (code), bench pending** — deviations: diagrams follow the app's light theme (the app
> has no dark theme yet); live status uses 404 / 407 only (405 / 406 need monitor / control points, which exist on the
> controller only after the configuration download of milestone 4c) · 2026-11-30 · read with `docs/PROJECT_SPEC.md` §3.7, §4, §6.4, §7.1–7.3, §8.3.
> Rule for this step: **every fact shown to the user (terminal names, counts, LEDs, DIP switches, field meanings)
> comes from an official HID document in `HID Doc/Extracted/` or from the spec.** Each description in the UI carries
> its source (guide + section) in the code next to it. Where the documents are silent, the UI says "to confirm on the
> bench" instead of guessing.

---

## 1. Outcome and acceptance criteria

An authorized user opens a controller and works in one **Hardware workspace**. From there they build the structure
(controller → I/O boards → readers → doors, plus enclosure/power inputs, alarm inputs and auxiliary relays), see
how it all connects, review what changed, and **publish** a new configuration version for the Gateway to apply.
After publishing they can watch the hardware's status on the same screen.

| # | Acceptance criterion |
|---|---|
| A1 | `/Scps/{id}/Hardware` shows a left rail with **System map · I/O boards · Readers · Doors · Enclosure & power · Inputs & relays · Review & publish · Status**, each with a count or warning badge. The current Details page links to it; Details keeps identity, connection and allocation. |
| A2 | **System map**: controller (with its three SIO ports: internal, RS-485 1, RS-485 2), each SIO with capacity meters (reader slots / inputs / relays used), each door; hovering a door highlights the boards and wires it uses. |
| A3 | **I/O boards**: each SIO shows an illustration of its model generated from `HardwareCatalog` (terminal labels exactly as printed on the board), port + address, and for external boards the **DIP-switch picture** for its address (switches 1–5 = address, per install guides PLT-04234/5/6 §5–6). Add / edit / remove use the existing modal forms. |
| A4 | **Readers**: per reader the board terminal (READER 1/2), interface (OSDP: address, baud, Secure Channel; Wiegand: keypad), model (VL70LF / Signo) and the door it serves; unassigned readers are flagged. OSDP vs Wiegand wiring notes from the X1100 guide §4. |
| A5 | **Doors**: a guided add/edit (entry reader → optional exit reader → lock relay → door contact → exit button → timings/mode) with a live **door plan** drawing and a timeline (badge → lock released `strike_t_min/max` → held-open alarm `dc_held`). Only free points/readers on the same controller are offered (existing domain rules). |
| A6 | **Enclosure & power**: per SIO the TAMPER / AC FAIL / BATT FAIL inputs with what each detects (X1100 guide §8), contact type, supervision, and the "monitored" switch (→ 113). Bulk "monitor all wired" per board. |
| A7 | **Inputs & relays**: every general input and relay with its role, derived not typed: *door contact / exit button / lock* (from a door), *alarm input* (monitored, not on a door → 113 monitor point), *auxiliary relay* (not a lock → 114 control point, pulse time), *unused*. Editable name, NO/NC, supervision, pulse. |
| A8 | **Review & publish**: the draft compared with the last published version as a list of changes (added / changed / removed per SIO, point, reader, door), plus checks (warnings, never blocking unless a domain rule fails), then **Publish** (existing `PublishAsync`). After publish, link to the Commands page for that version. |
| A9 | Each part has a short **"What is this?"** description and, where it helps, an illustration. Descriptions are sourced (see §3.4 fact table). |
| A10 | Modern, simple layout: works at phone width, light and dark theme, keyboard accessible, no horizontal scroll; illustrations are inline SVG (no images, no external libraries). |
| A11 | **Status** (only if decision D1 = B): per SIO online/offline, per reader online/offline, per input normal/active/fault, per relay on/off, per door locked/open/forced/held — from the Gateway, refreshed every 5 s, with "last updated" time. |
| A12 | Configuration and publish actions sit behind one authorization policy (decision D3). |

**Non-goals:** card formats, schedules, access levels, cardholders (steps 5–8); door control commands 311/308/307
(step 10 — Status shows state only); external SIO **models beyond X100/X200/X300**; elevator/anti-passback; changing
1107/1105 allocations (re-initialize flow, §3.7 rule 4a).

---

## 2. Current path and repository evidence

| Area | Evidence |
|---|---|
| Controller detail page | `AccessControl.Web/Features/Scps/Views/Details.cshtml` stacks `_ScpSummary`, `_ScpConfiguration`, `_SioPanels`, `_ReadersAndDoors`, `_ScpAllocation` on one long page. |
| Hardware actions | `ScpsController.Hardware.cs` (AddSio/EditSio/RemoveSio/EditInput/EditOutput), `ScpsController.ReadersAndDoors.cs` (Add/Edit/Remove Reader and Door), `ScpsController.Publishing.cs` (Publish, Commands). All modal forms via `wwwroot/js/modal-forms.js`. |
| Service boundary | `Application/Features/Scps/Interfaces/IScpService.cs` — CRUD for SIO/points/readers/doors, `PublishAsync`, `GetCommandsAsync`. |
| Domain | `Domain/Catalog/HardwareCatalog.cs` (X1100 internal 4+3 in / 4 relays / 2 ports / 4 slots; X100 same; X200 16+3 / 2; X300 2+3 / 12), entities `SioPanel`, `InputPoint` (Contact, Supervised, Monitored, Dedicated), `OutputPoint` (PulseSeconds), `Reader`, `Door`; `SioPanel.MaxRs485Address = 15`. |
| Snapshot / versioning | `ScpSnapshotBuilder.cs`, `ScpConfigurationSnapshot.cs`, `ScpConfigVersion` (immutable snapshot JSON + hash). |
| Compiler | `Infrastructure.Aero/Configuration/ScpConfigurationCompiler.cs`: 108 → 109 off → 110 → 111 → 112 → 113 (monitored inputs) → 114 (relays not used as a door lock) → 115 → 109 on. Roles in A7 mirror exactly this logic. |
| Live state today | `ScpConnectionStates` (online, firmware, applied version, apply state) only. **No 404/405/406/407 and no transaction persistence** in Gateway (grep: no hits). |
| Prototype | `docs/mockups/hardware-setup.html` (untracked) already explores this layout (rail, system map with wires, board/reader/DIP/door-plan SVGs, review & publish). It is the visual starting point, with corrections in §3.4. |
| Official sources read for this plan | Getting Started ch. 04 (monitor points on TAMPER/AC FAIL/BATT FAIL of every SIO; control points; 404 `com_status` 5 = online; 407 ACR status); Quick Start PLT-05005 §2.4 (hardware init order: SCP, access DB, ports, SIO, inputs physical+logical, outputs physical+logical, readers, ACRs); X1100 install guide PLT-04233 (up to 4 readers, 7 inputs, 4 outputs; READERS 1-2, INPUTS 1-4, RELAYS 1-4, TAMPER/AC FAIL/BATT FAIL; relay NO/C for strike, NC/C for maglock; supervised inputs with two 1 kΩ resistors; status LEDs; DIP modes); X100/X200/X300 guides PLT-04234/5/6 (DIP 1–5 address, 6–7 baud). |

---

## 3. Proposed design

### 3.1 Shape

Server-rendered MVC, same feature (`Scps`), same modal forms. No SPA, no new JS framework.

```
GET  /Scps/{id}/Hardware?view=map|boards|readers|doors|power|points|review|status   → ScpsController.Workspace
     renders Workspace.cshtml (rail + one view partial); each view = one partial, one service call
GET  /Scps/{id}/Hardware/Status (partial)   → polled every 5 s by hardware-workspace.js (only if D1 = B)
POST existing AddSio / EditSio / … / Publish  (unchanged; redirect back to the workspace view they came from)
POST /Scps/{id}/Hardware/Power/{sioId}      → bulk set monitored for TAMPER / AC FAIL / BATT FAIL
```

### 3.2 Layers

| Layer | Change |
|---|---|
| Domain | `HardwareCatalog` gains per-model **descriptive facts** (`SioModelSpec.Description`, terminal group labels, `AddressDipSwitches = 5` for external boards) with source comments. A pure `PointRole` derivation (`DoorContact`, `ExitButton`, `DoorLock`, `AlarmInput`, `AuxiliaryRelay`, `EnclosurePower`, `Unused`) on `Scp`, mirroring the compiler's 113/114 rules so UI and commands never disagree. No new tables for config. |
| Application | `IScpService`: `GetWorkspaceAsync(id)` → one `ScpWorkspaceDto` (SIOs with points + roles, readers with door, doors with resolved terminals, counts, checks); `GetDraftReviewAsync(id)` → `ScpDraftReviewDto` (diff of `ScpSnapshotBuilder` output vs latest `ScpConfigVersion` snapshot + checks); `SetEnclosureMonitoringAsync(scpId, sioId, dto)`. `ScpWorkspaceChecks` (pure): door without contact (no forced/held-open alarm), door without exit button or exit reader, PIN mode on a reader without keypad, reader not on a door, tamper not monitored. |
| Infrastructure | `ScpRepository`: read model query for the workspace (no-tracking projection); load latest version snapshot JSON for the diff. If D1 = B: `ScpHardwareStates` table (Gateway-written, keyed ScpId + kind + number) + migration `AddHardwareStatus`. |
| Infrastructure.Aero + Gateway (D1 = B only) | Status requests 404 / 405 / 406 / 407 after a successful apply and every N s while online; reply mappers for the SIO / MP / CP / ACR status replies and CoS transactions (2:x SIO comm, 7:x CoS, 9:x door) → `ScpHardwareStates`. Exact wrapper reply types and fields taken from SDK spec §8.3 commands and `aerochat1_4_15/StatusResponses.cs` at implementation time, not assumed now. |
| Web | `Features/Scps/ScpsController.Workspace.cs`; `Models/WorkspaceViewModels.cs`; `Views/Workspace.cshtml` + `_Ws*` partials; illustrations as Razor partials (`_IlluBoard`, `_IlluReader`, `_IlluDip`, `_IlluDoorPlan`, `_IlluController`); `wwwroot/css/hardware.css`; `wwwroot/js/hardware-workspace.js` (map wires + hover, door-form live plan, status polling). |

### 3.3 Diagrams

Default (decision D2 = A): **isometric "2.5-D" inline SVG**, generated from the catalog so they can never drift from
the data: board with its silk-screen labels (READERS 1-2, INPUTS 1-4, TAMPER / AC FAIL / BATT FAIL, RELAYS 1-4), the
reader ports coloured by the reader assigned, input/relay terminals coloured by role, status LEDs when Status is on.
Theme tokens for light/dark. Exploded "controller + RS-485 bus + boards + doors" view on the System map.
Option B: a rotatable 3D model (three.js from cdnjs) for the X1100 only — heavier, harder to keep accurate.

### 3.4 Facts and corrections (source → where it shows)

| Fact | Source | Note |
|---|---|---|
| X1100: up to 4 readers, 7 inputs, 4 outputs; terminals READERS 1-2, INPUTS 1-4, RELAYS 1-4, TAMPER, AC FAIL, BATT FAIL | PLT-04233 p.1 | matches catalog |
| Strike: NO + C; maglock: NC + C; diode across DC lock | PLT-04233 §5 | lock relay help text |
| Inputs NO/NC, unsupervised or supervised (two 1 kΩ 1 % resistors) | PLT-04233 §7 | input form help |
| TAMPER = enclosure switch; AC FAIL / BATT FAIL = power-supply contacts; same circuits as IN 1-4 | PLT-04233 §8 | Enclosure & power view |
| OSDP: two 2-conductor cables (power 18 AWG, data 24 AWG twisted shielded); > 200 ft → 120 Ω termination; Wiegand cable may not meet RS-485 | PLT-04233 §4 | reader view |
| X100 / X200 / X300: DIP 1–5 address, 6–7 baud, 8 unused | PLT-04234 §6, 04235 §5, 04236 §5 | **mockup draws 4 switches — fix to 5** |
| Monitor points needed for CoS; TAMPER/AC/BATT as MPs on every SIO; control points for aux relays | Getting Started ch. 04 | role derivation |
| 404 `com_status` 5 = SIO online; 407 ACR / reader status | Getting Started ch. 04, spec §8.3 | Status view |
| `dc_held` unit 2 s | spec §7.3 (SDK §8.2) | door timeline |
| VL70LF itself | **not in HID docs** (spec §2, open item 1) | UI shows "VL70LF — interface per datasheet (open item 1)"; no invented specs |

---

## 4. Ordered implementation steps

| # | Where | Change | Depends | Done when |
|---|---|---|---|---|
| 1 | `Domain/Catalog/HardwareCatalog.cs` | descriptive facts + DIP switch count + source comments | — | builds |
| 2 | `Domain/Entities/Scp*.cs`, `Domain/Enums/Scps/PointRole.cs` | `PointRole` derivation mirroring compiler 113/114/115 usage | 1 | builds; roles match compiler rules by reading both |
| 3 | `Application/Features/Scps/DTOs/ScpWorkspaceDtos.cs`, `ScpWorkspaceChecks.cs`, `ScpDraftDiff.cs`, `IScpService` + `ScpService` | workspace read model, checks, draft diff, enclosure bulk update | 2 | builds |
| 4 | `Infrastructure/Persistence/Features/Scps/ScpRepository.cs` | workspace projection; latest version snapshot read | 3 | builds |
| 5 | `Web/Features/Scps/ScpsController.Workspace.cs`, `Models/WorkspaceViewModels.cs`, `Views/Workspace.cshtml`, `_WsRail`, `_WsMap`, `_WsBoards`, `_WsReaders`, `_WsDoors`, `_WsPower`, `_WsPoints`, `_WsReview` | the workspace; existing modal actions return to `returnView` | 4 | each view renders with dev data |
| 6 | `Views/_Illu*.cshtml`, `wwwroot/css/hardware.css`, `wwwroot/js/hardware-workspace.js` | isometric SVGs, wires/hover, live door plan, theme tokens | 5 | light/dark + 375 px width checked |
| 7 | `Details.cshtml`, `_SioPanels`, `_ReadersAndDoors` | Details links to the workspace; old hardware sections removed from Details (no duplication) | 5 | Details shorter, nothing lost |
| 8 | Authorization (D3) | policy `HardwareConfiguration` on workspace POSTs + Publish | 5 | per D3 |
| 9 *(D1 = B)* | Infrastructure: `ScpHardwareStateRecord` + configuration + migration `AddHardwareStatus`; Aero: status request builders + reply mappers; Gateway: `HardwareStatusService` | live status pipeline | 4 | migration reviewed; Gateway logs 404/407 replies (bench) |
| 10 *(D1 = B)* | `_WsStatus.cshtml`, LEDs in illustrations, 5 s polling | Status view | 6, 9 | status shows "no data yet" without hardware, real values on bench |
| 11 | `docs/PROJECT_SPEC.md` §3.6 / §3.7, this plan | record step 4c, the address-range finding (§6 R2) and decisions | all | spec updated in the same change |

---

## 5. Verification

- `dotnet build AccessControll_App_poc/AccessControl.slnx` — 0 warnings introduced.
- Migration review (D1 = B only): one new Gateway-written table, no change to config tables.
- Manual, running Web (`localhost`, DB `AccessControl_poc`):
  1. Controller with SIO 0 only → map shows X1100 + internal board, meters 0 used.
  2. Add X100 on RS-485 1 address 3 → DIP picture shows switches 1+2 ON; board illustration shows READERS 1-2.
  3. Add two OSDP readers (addr 0/1) on READER 1 → reader view shows both on terminal READER 1; unassigned warning.
  4. Add door with entry + exit reader, lock Relay 1, contact IN 1, no REX → door plan + timeline correct; Inputs & relays shows roles; check "no exit button" absent because exit reader exists.
  5. Enclosure & power: "monitor all" on SIO 0 → TAMPER/AC/BATT monitored.
  6. Review: lists exactly the changes since last version; Publish → v+1; Commands page for v+1 (after Gateway compiles) contains 113 for the monitored inputs and 114 for Relays 2-4.
  7. Phone width 375 px and dark mode on every view; keyboard-only through the add-door flow.
- Bench (D1 = B): Status shows SIO 0 online (404 `com_status` 5), VL70LF online (407), door contact change visible.

---

## 6. Risks, assumptions, open decisions

| # | Item |
|---|---|
| D1 | ✅ **Decided 2026-11-30: B** — live hardware status included (Gateway 404/405/406/407 + CoS → `ScpHardwareStates`); steps 9–10 are in scope. Full check needs the bench. |
| D2 | ✅ **Decided 2026-11-30: A** — isometric SVG generated from the catalog. |
| D3 | ✅ **Decided 2026-11-30: A** — named policy `HardwareConfiguration` on configuration and publish actions, allowing all until sign-in is added (spec §3.7 "Web access (later)"). |
| R1 | VL70LF is not in the HID documents (open item 1): the UI shows only what we configure, never invented capabilities. |
| R2 | **Finding:** install guides give external boards 5 address DIP switches (0–31), but the app caps RS-485 addresses at 15 (`SioPanel.MaxRs485Address`, spec rule 7 "max 16 SIOs per port"). Before changing anything, confirm the per-port limit in SDK spec (cmd 109 `address`). Until then keep 15 and say so in the UI. **Resolved 2026-12-02:** SDK §6.3 allows 0–31 and §6.2 limits a port to 16 boards — `MaxRs485Address` = 31 (spec §6.4). |
| R3 | Monitor/control point numbering is positional (compiler); the role view must use the same derivation (step 2) to stay consistent. |
| R4 | Status reply decoding is unproven on .NET 10 against real hardware (spec open item 9). |
