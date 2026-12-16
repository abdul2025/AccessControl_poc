# Steps 5–8, round 1: thin slice to the first granted card

Decided 2026-12-03 (user): build the shortest path to a card being **granted / denied** on the bench (X1100 + HID
Signo 40K), then widen each step in round 2. Binding references: `docs/PROJECT_SPEC.md` §6.1 (download order), §6.3
(1105 card record), §7.4–7.6; HID Getting Started ch. 05 (formats → holidays → time zones → access levels → cards);
SDK §8.7 (1102), §9.2 (3103), 2116, 5304 / 3305, §11.10.4–11.10.7 (card transactions).

> **Changed 2026-12-15** (`PROJECT_SPEC.md` §3.8): parts 2 and 3 are not built as written here. Access levels come from
> reader groups and a schedule (2026-12-16), and level numbers are allocated **per controller**, not 1–254 system-wide. Part 1 is unchanged.

## 1. What round 1 delivers

| # | Piece | Users see | Controller gets |
|---|---|---|---|
| A | **Card reads** | A live list of every card presented: raw bits (count, binary, hex) before a format exists; format, facility code, card number, granted / denied + reason after | — (Gateway stores 3:x, 5:x, 6:x transactions) |
| B | **Card formats** (system-wide, max 8) | Add from a preset (H10301 26-bit, H10304 37-bit, H10302 37-bit — values from SDK §8.7.4 / Getting Started ch. 05) or a custom layout read off the card reads page | **1102** per format; 1102 `function_id` 0 for a number no longer used; every ACR's 115 `cd_format` = bitmap of the defined formats |
| C | **Schedule "Always"** (built in, no UI) | Shown as the schedule of every access level | **3103** time zone 1, mode 1 (always active), 0 intervals — exactly HID's example |
| D | **Access levels** (system-wide) | Name + the access points it opens (any controller), schedule Always | **2116** per level: `tz[acr]` = 1 for its doors on this controller (entry ACR **and** paired exit ACR), 0 elsewhere; levels removed since an earlier version → all zeros |
| E | **Cardholders + card** | Name, employee number (optional), card number, PIN (optional, 4 digits), active, access levels (≤ 32); per controller: sent / pending | **5304** card record (active flag, card number, issue code 0, PIN, level numbers); **3305** delete |

Round 2 (not now): weekly schedules + holidays (1104 / 3103 mode 2), several cards per person, suspend / replace with
issue code, activation / expiry dates, use limit, card read (1709) check, 211 card-DB save to flash (open item D3).

## 2. Key decisions

1. **Formats, the Always schedule and access levels are configuration** — part of each controller's published version
   (snapshot + compiler), downloaded in the spec §6.1 order after 115: `1102 → 3103 → 2116`. A changed format or level
   therefore shows "unpublished changes" on the controllers it affects. New snapshot fields are optional, so versions
   published earlier compile exactly as before (same hash).
2. **Cards are not versioned** (spec §3.3: desired state in the DB; on (re)connect the Gateway re-provisions). A
   Gateway **CardSyncService** keeps every accepted controller whose configuration is applied equal to the desired card
   set:
   - desired on controller X = every card of a cardholder with at least one access level that has a door on X;
     inactive cards are sent with the active flag cleared (→ 6:1 "deactivated card");
   - applied state per controller in `ScpCardStates (ScpId, CardNumber, RecordHash, AppliedAtUtc)`, written by the
     Gateway only; differences → 5304 (new / changed) or 3305 (no longer desired), state updated on CmndStatus OK;
   - on connect, if the ID report's `db_active` differs from the applied count (bulk erase, replaced controller), the
     state is cleared and every card is sent again.
3. **5304, not 8304.** 8304 = 5304 + free-form fields (needs firmware ≥ 1.30.0, open item 2); we define no free-form
   fields (1105 `nFreeformBlockSize` 0), so 5304 works on every firmware. Spec §7.6 is updated with part 3 (E).
4. **Card record matches our 1105** (§6.3, identical to HID's guide): card ID 4 bytes (1 … 4,294,967,295), 4 PIN digits,
   8-bit issue code (sent as 0), activation / deactivation dates (sent as 0 = none), 32 access levels per card.
   SDK §8.1.2: when facility code and issue code are not configured only the card number is checked; when they are,
   facility code, issue code and card number are checked. How a format with a facility code but no issue-code bits
   behaves against issue code 0 is verified on the bench (first 6:x after step 3).
5. **Numbers are host-allocated** (spec §3.5 rule 6): format 0–7, access level 1–254 (0 = none; 1107 allocates 255),
   time zone 1 reserved for Always.
6. **Card reads are stored by the Gateway** in `CardReads` (append-only, unique per controller + transaction serial) —
   a first slice of step 9, limited to card transactions.

## 3. Build order (each ends testable on the bench)

1. **A + B**: card reads page + card formats → present a card: 3:1 raw → define the format → publish → 5:5 "not in
   card file" with the decoded number.
2. **C + D**: Always schedule + access levels → publish → 2116 on the controller.
3. **E**: cardholders + card sync → present the card → **6:x granted**, relay clicks; deactivate → 6:1 denied.

### Status

| Part | State |
|---|---|
| 1 (A + B) | ✅ code 2026-12-03 (spec §7.4 "Implemented"). Checked: compiler output equals HID's 1102 strings (H10301 facility 99, H10302), `cd_format` bitmap, removed number → function_id 0, a snapshot without formats keeps its JSON / hash; decoder parity + values on a built 26-bit card; transaction mapper (raw bits, card number > 2³¹); Web create / edit / stale edit 409 / duplicate 409 / layout 422 / remove, Card reads page with test rows (removed afterwards). |
| Bench | Unblocked 2026-12-03: milestone 4c (apply engine) now sends each published version after acceptance (verify → download → marker → flash → 303). Next on the bench: publish the controller with the reader, door and card format → run log *In sync* → present a card → 5:x with the decoded number on Card reads. |
| 2 (C + D), 3 (E) | not started |

## 4. Verification

Compiler output checked with a scratch console (as in 4c-fix); Web flows through the running app; bench steps in
spec §11 rows 6–7.
