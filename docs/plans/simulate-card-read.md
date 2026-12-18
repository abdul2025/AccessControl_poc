# Simulate a card read (commands 342 / 331)

> **Removed 2026-12-18** together with the Card reads page (migration `RemoveCardReadsActivityAndSimulation`). Kept as a record; see spec §8.4.

Proposed 2026-12-05. The bench has an X1100 and a Signo 40 but **no card** (spec open item 4 still open). This plan lets
the administrator make the controller process a card read without a physical card, so the path *controller → access
decision → transaction → Gateway → Card reads page* can be tested now, and grants can be tested later (parts 2–3 of
`docs/plans/step-5-8-card-thin-slice.md`).

Binding references: `docs/PROJECT_SPEC.md` §3.3 / §3.7 rule 9 (command outbox), §7.4 (card formats, card reads), §8.4
(331 / 342 listed as "host-simulated card read"); SDK Specification PLT-04238 B.5 **§8.17 (command 331)**, **§8.24
(command 342)**, §8.22 (command 339, keypad — not in scope); wrapper `HIDAeroWrap64.dll` 4.7.1.32 (SDK package 4.7.1.41). The SDK
specification is HID confidential: this plan cites it by section and uses its field names only.

## 1. What HID defines (checked in the SDK and the wrapper, 2026-12-05)

| Command | Wrapper | What the controller does | Fields (in order) |
|---|---|---|---|
| **342** Host Simulated Card Read **Raw** (§8.24) | `enCcCardSimRaw` / `CC_CARD_SIM_RAW` | Handles the bits as if the ACR's reader had read them: the **card formats (1102) decode them**, then the normal access decision | `nScp`; `nCommand` 1 = binary bits written in hex (2 / 3 = forward / reverse nibbles, magnetic stripe — not used); `nAcr`; `e_time`; `count` = number of bits; `raw_data` = the bits as hex characters (max 100 characters) |
| **331** Host Simulated Card Read (§8.17) | `enCcCardSim` / `CC_CARD_SIM` | Handles an **already decoded** card as if the ACR's reader had read it: no bit decoding, straight to the access decision | `nScp`; `nCommand` 1 = process (any other value disables the command); `nAcr`; `e_time`; `nFmtNum` (card format number); `nFacilityCode`; `nCardholder` (card number, 64-bit); `nIssueCode` |
| 339 Host Simulated Key Press (§8.22) | `enCcKeySim` / `CC_KEYS_SIM` | Key presses at an ACR (for Card and PIN mode) | not in scope: the POC doors are card only (spec §7.3 `default_mode` 5) |

Common to 331 and 342, per HID:

- **The ACR's configuration decides everything**: access mode, card formats, card database, strike, door contact. A
  simulated read of a valid card **unlocks the door**, exactly like a real one.
- **`e_time`** is a UTC time in seconds since 1970: the controller runs the command only while its own clock is
  before that time; −1 disables the check.
- The simulated read bypasses the reader, so it works even with the reader unplugged. It tests the controller and the
  app, **not** the Signo or its wiring. Live status (407) and a real card remain the proof for the reader.

## 2. What it delivers

On the **Card reads** page, with a controller selected, a **Simulate a card read** panel:

| Field | Values |
|---|---|
| Access point | The controller's **applied** ACRs: each door's entry ACR and paired exit ACR, by name ("Main door", "Main door (exit reader)") |
| How | **As raw bits — like a real reader (342)** (default) · **As a decoded card (331)** |
| Raw bits | Layout = a HID preset (H10301 26-bit, H10304 37-bit, H10302 37-bit) **+ facility code + card number** → the app builds the bits with correct parity · or **custom**: bit count + hex |
| Decoded card | Card format (one of the defined formats) + facility code + card number; issue code 0 |

The panel then shows the outbox history for simulated reads (requested, sent, *accepted by the controller* / failed),
and the resulting transaction appears in the Card reads list like any real read, with a **Simulated** tag
(§3 decision 6).

Use on the bench, in order:

| When | Simulate | Expected on Card reads |
|---|---|---|
| Now (no card format yet) | 342, H10301, facility 10, card 1234 | **3:1 raw**, 26 bits, the same bits the app sent; the H10301 preset decodes them to facility 10, card 1234 → "Add as card format" |
| After the H10301 format is published | the same 342 | **5:5 "Not in the card file"** with facility 10, card 1234 |
| After part 3 (cardholders) | 342 or 331 with an enrolled card | **6:x granted**, the lock relay operates |
| Any time | 331 with the format number | The same decision, without the bit decoding |

## 3. Key decisions

1. **342 first, 331 second.** 342 goes through the controller's card formats exactly like the Signo's output does, so
   it also proves our 1102 formats and the Card reads decoding; 331 skips that step. Both are built; 342 is the
   default.
2. **The bits are built by the app from the same layouts it decodes with.** New `WiegandEncoder` in
   `Domain/Catalog`, the inverse of `WiegandDecoder` (same `WiegandLayout`, same parity rules). Check: for every preset,
   `Decode(Encode(facility, card)) == (facility, card, parity OK)`.
3. **Bit order in `raw_data`**: bits written as hex characters, first bit = most significant bit of the first
   character, padded with zeros to whole characters (e.g. 26 bits → 7 hex characters). This is the same order as the
   stored raw reads (first bit = 0x80 of byte 0). It is **checked on the bench**: the 3:1 the controller reports back
   must contain the bits that were sent.
4. **`e_time` = the time the Gateway posts it + 60 s.** A simulated read must never happen later, unexpectedly (it can
   open a door). The controller clock is set by 302 on every connect and daily, so 60 s is enough. If the bench shows
   commands refused because the clock is off, the clock is the bug, not the margin.
5. **Through the existing command outbox** (spec §3.3, §3.7 rule 9): two new `ControllerCommandKind`s,
   `SimulateCardRaw` (342) and `SimulateCard` (331), sent by the Gateway's `CommandDispatchService`, completed from the
   command status, pending lifetime 5 min as for reader linking. The Web never talks to the controller.
6. **"Simulated" tag**: the controller's transaction does not say it was simulated (nothing in §8.17 / §8.24 or the
   transaction section). The Card reads page tags a read as Simulated when a simulate command on the same controller
   and ACR completed within 10 s before it and its card data (bits or card number) is equal. This is display only;
   the read itself is stored like any other.
7. **Only for an accepted, online controller whose applied configuration contains the ACR.** Otherwise the request is
   refused with the reason ("controller offline", "publish the controller first").
8. **Safety**: the confirmation says "the controller handles this like a real card — a valid card unlocks the door".
   Who asked and when is stored on the command (`RequestedBy`, `RequestedAtUtc`). Policy `HardwareConfiguration`, as
   reader linking; once sign-in exists, technicians only.

## 4. Changes by layer

| Layer | Change |
|---|---|
| Domain | `ControllerCommandKind.SimulateCardRaw = 3`, `SimulateCard = 4`; `ControllerCommand` gains an optional owned `SimulatedCard` value (mode, bit count, raw hex, format number, facility code, card number, issue code) and a factory `RequestSimulatedRead(...)` that validates it (bit count 1–400, hex length = ⌈count / 4⌉ ≤ 100, card number ≥ 0). `WiegandEncoder` (decision 2). |
| Application | `IControllerCommandService.RequestSimulatedReadAsync(scpId, acrNumber, SimulatedCardDto)`: checks online + applied ACR, encodes preset input, stores the command. `DispatchableCommandDto` carries the `SimulatedCard`. Card reads list: the Simulated tag query (decision 6). |
| Infrastructure | Owned-type columns on `ControllerCommands` (all nullable), migration `AddSimulatedCardRead`. |
| Infrastructure.Aero | `AeroCommand.HostSimulatedCardRead = 331`, `HostSimulatedCardReadRaw = 342`; `CardSimulationCommands` (Sessions) builds `CC_CARD_SIM_RAW` / `CC_CARD_SIM` with the §1 field values and posts them to the session's driver ID, like `ReaderLinkingCommands`; `AeroCommandText` logs the HID string form. |
| Gateway | `CommandDispatchService.PostAsync`: two new cases. Nothing else: the resulting transaction already flows through `ReplyProcessingService` → `CardReadRecorder`. |
| Web | `Features/CardReads`: `_SimulatePanel.cshtml` (form + recent simulated reads), `SimulateCardViewModel` with validation, POST action `Simulate` (PRG back to the page with the controller selected); the list shows the Simulated tag. |

## 5. Build order

1. `WiegandEncoder` + round-trip check for the three presets (scratch console, as for the decoder).
2. Aero command builders; check the HID string form of a 342 and a 331 against the field order in §1.
3. Domain / persistence / migration, Application service, Gateway dispatch.
4. Web panel and Simulated tag.
5. Spec: §8.4 row "implemented (plan: simulate-card-read.md)", §3.3 outbox kinds, §12 bench items below.

## Status

| Part | State |
|---|---|
| Build | ✅ code 2026-12-05; migration `AddSimulatedCardRead` applied (6 nullable columns on `ControllerCommands`). |
| Checked | Scratch console: encoder round trip for H10301 / H10304 / H10302 (2,000 random cards each, parity OK, same values), H10301 facility 10 / card 1234 worked out by hand (`0502690`), out-of-range refused; `SimulatedCard` limits; wrapper structures carry the §1 fields (`342 1234 1 0 <e_time> 26 "0502690"`, `331 1234 1 1 <e_time> 0 10 1234 0`). Web (second instance): Card reads with a controller selected shows the button; the form lists the applied access points and layouts; missing card number / hex and out-of-range values → 422; offline controller → refused, nothing stored; unknown controller → 404; Readers workspace view unchanged. |
| Not checked | The online path (stored command → Gateway posts 342 / 331 → controller answer) needs the X1100: spec open item 21. |

Differences from the plan, decided while building:

- The wrapper names the 331 card number field `nCardholderId` and the 342 structure `CC_CARD_SIM_RAW` (the SDK PDF
  prints `nCardholder` / `CC_CAR_SIM_RAW`); the wrapper names are used.
- The card is stored as six plain nullable columns (`CardBitCount`, `CardRawHex`, `CardFormatNumber`,
  `CardFacilityCode`, `CardNumber`, `CardIssueCode`) and read back as `SimulatedCard`, not as an owned type.
- The command text for the log is written by `CardSimulationCommands.Describe` (`AeroCommandText` cannot write the
  `raw_data` character array).
- Layouts offered: the card formats of the **applied** version first ("F:n"), then HID presets not already among them
  ("P:key"). An empty facility code on a decoded read takes the format's own facility code (0 when it checks none).
- Simulated tag: same controller and ACR, received from 5 s before to 15 s after the command was stored as sent, and
  for a 3:x the same bits / for a 331 the same card number.

## 6. Bench checks (to add to spec §12 when implemented)

1. 342 H10301 with no card format → 3:1 with **exactly the bits sent** (confirms decision 3) and command status OK.
2. 342 after the H10301 format is published → 5:5 with the decoded facility and card number.
3. 331 with format 0 → same 5:5, no 3:1.
4. A 342 / 331 with `e_time` already past (temporary test value) → does the controller **NAK** it or accept it and
   do nothing? Decides how the panel reports it.
5. Does a simulated read on an ACR whose reader is unplugged still produce the transaction? (Expected yes: HID
   describes it as the ACR's read, not the reader's.)
6. After part 3: a simulated read of an enrolled card → 6:x granted, the strike relay operates for the door's unlock
   time, the door contact (if wired) gives no forced-open alarm.
