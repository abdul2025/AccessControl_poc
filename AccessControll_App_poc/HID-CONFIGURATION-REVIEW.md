# HID Aero configuration review — 2026-12-03

Reviewed as an HID Aero integrator: what the app sends to the X1100, in which order, with which values, and what an
administrator has to fill in to get there. Sources: `docs/PROJECT_SPEC.md`, the compiler
(`Infrastructure.Aero/Configuration/ScpConfigurationCompiler.cs`), the apply engine (`Gateway/Services/
ConfigurationApplyService.cs`), every Web form and workspace view, HID's Getting Started guide (ch. 02–05), the X1100 /
X1100C installation guides, HID's sample configuration files (`aero_config_files`), and the SDK Specification (cited by
section only — HID confidential).

**Verdict.** The command sequence and its order match HID's documented order (SDK §5.15, Getting Started ch. 04–05), and
the values follow HID's own samples wherever HID gives one. There are no blocking errors in the configuration. The main
gaps for this stage:

1. Nothing has run on the bench yet.
2. The administrator cannot see alarms: door forced or held open, tamper, power faults and boards going offline are
   received but not stored.
3. The "re-initialize required" outcome leads to an action that doesn't exist yet.

The admin side can be made simpler without losing anything the controller needs. §4 lists what to keep, what to simplify
and what can go.

---

## 1. Configuration order — ours vs HID

| # | HID order (SDK §5.15, Getting Started) | What the app sends | Status |
|---|---|---|---|
| 1 | 1107 SCP device spec — accepts an IP Client connection | 1107, values from the controller record (§6.3); every connection | ✅ |
| 2 | 1105 access database spec — next command after 1107 | 1105 right after 1107 | ✅ |
| 3 | 1116 DST — before the first 302 of every IP Client connection | 1116 with one past entry (Saudi: no DST) | ✅ (bench: open item 13) |
| 4 | 302 time set | 302 on connect **and now every 24 h while connected** (added in this review) | ✅ |
| 5 | Verify before downloading (SDK §5.13–5.14) | 1853 allocation check → 1851 config marker | ✅ |
| 6 | 108 SIO drivers | One per port in use, fixed driver numbers | ✅ |
| 7 | 109 SIO **disabled** | Every board disabled while it is configured; removed boards stay disabled | ✅ (HID's recommended pattern) |
| 8 | 110 inputs | Every input; exit buttons debounce 2, others 4 (HID recommendation) | ✅ |
| 9 | 111 outputs | Every relay | ✅ |
| 10 | 112 readers | OSDP clear for removed readers first, then readers | ✅ |
| 11 | 113 monitor points / 114 control points | Unused ones unlinked (SIO −1) first, then current | ✅ |
| 12 | 115 ACRs | Unused ACRs cleared, then doors (entry + paired exit ACR) | ✅ |
| 13 | 109 SIO **enabled** | Every board enabled | ✅ |
| 14 | 308 ACR mode | Per ACR — `default_mode` only applies after a warm start | ✅ (bench: open item 18a) |
| 15 | 1102 card formats | Stale numbers disabled, then formats | ✅ |
| 16 | 1104 holidays → 3103 time zones → 2116 access levels | — | ⏳ part 2 (holidays: round 2) |
| 17 | 5304 / 8304 cards | — | ⏳ part 3 (5304: works on every firmware) |
| 18 | Save to flash 211 (host 4, card 5) | After the marker | ✅ |
| 19 | Status checks (401 / 403 / 404 / 407) | Live status polls every 30 s | ✅ |
| 20 | 303 enable transactions | Once per session, after the first apply run, in every outcome | ✅ |

**Order recommendation for parts 2 and 3:**

- Keep 3103 and 2116 inside the versioned configuration, after 1102. The marker and `211 … 4` then cover them.
- Keep cards **outside** the version, as planned: a separate card sync.
- After a batch of 5304 / 3305 commands, send `211 <scp> 0 5` so the card database survives a power cut. A card change
  happens without a configuration download, so the existing 211 does not run for it.
- An access level points at ACR numbers. When an access point is removed and its number reused, a level that is not
  republished keeps the old meaning. Compile 2116 for **every** level on each publish, as is already done for 1102.

---

## 2. Command-by-command check

| Command | Value / behaviour | HID reference | Finding |
|---|---|---|---|
| **1107** | 60,000 events, 32 SIO, 615 MP, 388 CP, 64 ACR, 255 levels, GMT −10800 | HID: ≥ 60,000 events maximises memory | ✅ Changing it needs 301 (erases the controller) — see §3, R3. |
| **1105** | 100,000 cards, 4-byte number, 4-digit PIN, issue code, dates, use limit, 32 levels per card | Getting Started ch. 05 | ⚠️ **100,000 × this record size is not verified.** Run HID's card size calculator (`HID Doc/Extracted/Tools`) before the first card goes down; a too-large `nCards` is NAK'd or leaves no room for events. |
| **109** | Internal SIO = number 0, `nSio` 32 | HID samples number the internal SIO 32 with `nSio` 33 | Fine for the POC (31 external boards). Documented in spec §6.4. |
| **109 flags 0x20** | High-to-low input order when exit buttons are on the higher input | SDK §6.3.1 | ✅ Prevents false "forced open" with HID's standard wiring. |
| **110** | Door contact NC, exit button NO (form defaults); all other inputs NO | Getting Started ch. 04, `01_X1100_init.ini` | ✅ Checked this session. |
| **113** for Tamper / AC fail / Battery fail | Monitor point when *Monitored* is ticked | SDK §6.3: Aero has no SIO tamper / power source type — create a monitor point | ✅ Correct. Without *Monitored* the X1100 reports **nothing** for its enclosure tamper or power fault. |
| **112** | OSDP: dt_fmt 1, LED mode 7, baud + address; Secure Channel adds no-discover; link with 308 mode 29 | `04_four_osdp_readers.ini` | ✅ |
| **115** | strike mode 1 (relock on open), offline mode 3, filter flag 0x20, `dc_held` in 2-second units, `cd_format` = all formats | SDK §8.2 | ✅ See R5 and R6 for two optional flags. |
| **308** | After 115 for each ACR | SDK §8.2 field 33 | ✅ |
| **1102** | HID's presets; facility −1 = not checked | SDK §8.7.4 | ✅ H10302 and H10304 are both 37-bit: if both are defined, parity and the facility code decide. Define only the formats the site really has. |
| **1852 / 1851** | 40-byte marker (version + SHA-256) | SDK §5.14 leaves the layout to the host | ✅ Bench: open item 20. |
| **303** | `-2` (resume from the last reported) | SDK | ✅ |

---

## 3. Recommended additions and enhancements (this stage)

Ordered by value for the POC. ✅ = done in this review.

| # | What | Why (HID / operations) | Effort |
|---|---|---|---|
| R1 | **Bench run of the apply engine and card reads** (spec open item 20, then 18, 13, 12) | Every later step uses the same download path; the X1100 is the only proof | Bench time |
| R2 | ✅ **Daily clock sync (302)** while a controller stays connected | Spec §6.2 said "daily", but the Gateway only set the clock on connect. An IP Client X1100 can stay connected for weeks; its clock time-stamps every event and evaluates every schedule (part 2). | Done |
| R3 | **"Re-initialize controller" action** (spec §3.7 rule 4a) | The apply engine stops with "re-initialize required" when the 1853 allocations are smaller than 1107 (e.g. a controller that still has another system's database). The admin has no button for it. Flow: confirm → collect events → **301** → reconnect → full download. | Medium |
| R4 | **Events page (first slice of step 9)** | Only card transactions are stored. Door forced / held open (9:x), exit button (8:x), monitor points — tamper, AC / battery fail (7:x) — and SIO / reader offline are only written to the Gateway log. An admin cannot see an alarm. Store every transaction in one append-only table, using the same duplicate rule as `CardReads`. | Medium |
| R5 | **Door without a door contact → 115 `ACR_F_ALLUSED` (0x0008)** | Without a contact the controller cannot see the door open, so every grant is logged as "not used". With the flag the grant counts as used. It changes 115 only for doors without a contact, so those controllers need republishing. | Small |
| R6 | **Door forced open filter (115 extended flag `ACR_FE_DFO_FLTR`)** — decide on the bench | Ignores a forced-open report when the door reopens within 3 s of closing (a bouncing door). Turn it on if the bench door produces false forced-open events. | Small |
| R7 | **Replace controller** action (spec §3.7 rule 4) | Today the identity lock (correct) leaves no way to swap a failed X1100. Clear the serial, let the new one be adopted, then a full download (the marker is missing → automatic). | Small–medium |
| R8 | **Firmware check** (spec §3.7 rule 4b) | The ID report firmware is stored but not compared. Show a warning when it is below the supported version (open item 2). | Small |
| R9 | **1105 capacity check** with HID's card size calculator, recorded in spec §6.3 | Must be done before part 3 | Small (desk) |
| R10 | Part 2 then part 3 as planned (`docs/plans/step-5-8-card-thin-slice.md`) | First granted card | Planned |

Not recommended now (keep for round 2 or later): holidays and weekly schedules, anti-passback, two-card rule, use limits,
held-open pre-alarm, custom EOL tables (1101), LED / buzzer customisation (122), elevator control.

---

## 4. Admin simplification

The administrator's job is: **add the controller → describe what is wired → publish → add people and cards.** Everything
else should be filled in, derived or hidden.

### 4.1 Must stay (the controller needs it, or it prevents a real fault)

| Item | Why it cannot go |
|---|---|
| Controller number, site, name | 318 and every command address the controller by this number |
| Boards: model, RS-485 port, address | 108 / 109 — must match the board's DIP switches |
| Reader: terminal, interface, OSDP address, speed, Secure Channel | 112 — must match the reader |
| Access point: entry reader, lock relay, contact, exit button, contact types, timings, access mode | 110 / 115 / 308 |
| Exit reader access mode | Stops a keypad-less exit reader from locking people in on a Card and PIN door |
| Supervised / Monitored per input | Supervision must match the resistors fitted; monitoring is the only way the X1100 reports tamper and power faults (§2) |
| Review & publish | The admin must see what changes before it reaches the door |
| Card formats | Without one, no card is recognised |

### 4.2 Simplified in this review ✅

| Before | Now |
|---|---|
| Reader "Reader number 0–3" with an explanation | "Wired to": *READER 1 terminal*, *READER 2 terminal*, *… second OSDP reader* |
| Controller "SCP Host assigning number" | "Controller number (SCP ID)" |
| Door contact / exit button type set elsewhere (Inputs & relays) | On the access point form, defaults NC / NO as HID wires them (earlier today) |
| Tamper / AC / Battery default NC (alarm on an unwired input) | Normally open, as in HID's samples (earlier today); Enclosure & power text updated |

### 4.3 Recommended simplifications (not done — they change how pages are organised)

| # | Change | Effect for the admin |
|---|---|---|
| S1 | **Create controllers only from "Available controllers"** (adopt). Keep pre-registration by serial and IP Server under *Advanced*. | The serial, model and connection mode are never typed. IP Client is this project's mode (spec §5.1). |
| S2 | **Merge "Enclosure & power" into "Inputs & relays"** as its own section | One page for every input; the workspace goes from 8 views to 7 |
| S3 | **"Standard door" as the main button, "Custom access point" as the secondary one** | Most doors follow HID's layout: one click, then check |
| S4 | **Reader model drives the defaults** (VL70LF → OSDP, keypad from the datasheet) once open item 1 is answered | Interface and keypad are rarely touched |
| S5 | **Card format from a card read**: a "Use this format" button on a card read that matched a preset or decoded cleanly | No bit positions typed; offset and flags already sit under *Advanced* |
| S6 | **Show terminal names, not slot numbers** everywhere ("READER 1 · SIO 0" instead of "SIO 0, reader 0") | Same wording as the terminals on the board |
| S7 | **Gateway driver page: status and Available controllers for everyone**; the driver command details only for technicians (later, with roles) | The admin sees "Gateway running, 1 controller waiting" |

### 4.4 What can be removed or hidden

| Item | Proposal |
|---|---|
| Relay **pulse time** on a relay used as a door lock | Hide it: the door's unlock times apply; the pulse time only matters for an auxiliary relay (114) |
| **Description** fields on readers and boards | Keep, but collapsed — optional notes |
| Memory allocation on the controller form | Already read-only after creation; keep it collapsed under *Advanced* |
| Nothing else | Every remaining field maps to a controller value that has no safe automatic default |

---

## 5. Changes made in this review

| File | Change |
|---|---|
| `Infrastructure.Aero/Sessions/ControllerAcceptance.cs` | `SyncClock` — 302 on its own |
| `Gateway/Services/ConfigurationApplyService.cs` | 302 every 24 h per connected controller, never during an apply run; logged |
| `Web/Features/Scps/Views/_ReaderFields.cshtml`, `ReaderAndDoorViewModels.cs` | Reader slot chosen by terminal name ("Wired to") |
| `Web/Features/Scps/Models/ScpViewModels.cs` | Label "Controller number (SCP ID)" |
| `Web/Features/Scps/Views/_WsPower.cshtml` | Text matches the normally open default |
| `docs/PROJECT_SPEC.md` §6.2 | Daily 302 marked implemented |

None of these change the configuration commands, so published versions keep their command hash.

## 6. Bench questions this review adds

1. Does a monitored Tamper input on the X1100 report 7:x when the enclosure opens, and in which state with the cover
   closed? This decides NO or NC for this enclosure.
2. Does the bench door produce false forced-open reports? This decides R6.
3. Does a daily 302 show up as a clock correction event? It shouldn't be reported as an alarm.
