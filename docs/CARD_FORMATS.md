# Card formats: field dictionary

| | |
|---|---|
| **Date** | 2026-12-17 |
| **Scope** | Every field on the **Card formats** page: what it means, its limits, and the value sent to the controller |
| **Command** | 1102 Card Formatter Configuration, one command per format and controller |
| **Binding reference** | [`PROJECT_SPEC.md`](PROJECT_SPEC.md) §7.4 |
| **Sources** | HID Aero SDK Specification §8.7 (HID confidential: explained in our own words, never quoted) · our code (`CardFormat`, `WiegandLayout`) |

## 1. What a card format is

A card sends only a row of bits (0 and 1). A card format tells the controller where the numbers are in that row.

```text
card → reader → bits → card format → facility code + card number → card record → access levels → open or refuse
```

A format does **not** give access. It only reads the number.

| Rule | Detail |
|---|---|
| Shared | One list for all controllers. Every access point accepts every format |
| Maximum | 8 formats (HID limit per controller) |
| When a change applies | After each controller is **published**. Until then it keeps the old formats |
| No matching format | The card is refused and its raw bits are written to the Gateway log (event 3:1) |

## 2. How to count bits

- The first bit the reader sends is **bit 0**, not bit 1. A 26-bit card has bits 0 to 25.
- Each part of the card has two fields: **bits** (how long it is) and **from bit** (where it starts).
- **0 bits** means the card does not have that part.
- A part may not run past the end of the card.

Example, HID H10301 26-bit:

```text
bit    0      1 ........ 8      9 ................ 24      25
       P      facility code     card number                P
              (8 bits)          (16 bits)
       even                                                odd parity
```

## 3. Main fields

| Field | Meaning | Allowed | SDK field |
|---|---|---|---|
| **Number** (*No.*) | The format's place on the controller. The system picks the first free one and it never changes. After a format is removed, a new format can use its number | 0–7 | `number` |
| **Name** | The name people see. Not sent to the controller | Required, up to 100 characters, no repeats | — |
| **Facility code to accept** | The only facility code this format accepts. **Empty = any facility code** | 0 up to the largest value its bits can hold. Must be empty if the card has no facility code | `facility` (empty is sent as −1) |
| **Bits on the card** | Total number of bits the card sends, parity included | 1–800 | `bits` |

> **Empty facility code:** two cards with the same card number but different facility codes look like the same card and
> share one set of permissions. See §7.

## 4. Bit layout fields

| Field | Meaning | Allowed | SDK fields |
|---|---|---|---|
| **Facility code: bits / from bit** | Where the facility code is. It usually identifies the organization or site | 0–32 bits | `fc_ln` / `fc_loc` |
| **Card number: bits / from bit** | Where the card number is. This number finds the card record | 1–32 bits (our software's limit; the controller keeps 64) | `ch_ln` / `ch_loc` |
| **Even parity: bits / from bit** | The group of bits used for the even check, including the parity bit. The count of 1s must be **even** | 0 = no check | `pe_ln` / `pe_loc` |
| **Odd parity: bits / from bit** | The same for the odd check. The count of 1s must be **odd** | 0 = no check | `po_ln` / `po_loc` |
| **Issue code: bits / from bit** | A small version number for a re-issued card, so the old card can be told apart. None of our ready formats has one | 0–8 bits | `ic_ln` / `ic_loc` |

**Parity** finds reading mistakes, such as a lost or changed bit. It is not a security feature.

How many different values a field can hold:

| Bits | Largest value |
|---|---|
| 8 | 255 |
| 16 | 65,535 |
| 19 | 524,287 |
| 32 | 4,294,967,295 |

## 5. Advanced fields

| Field | Meaning | Allowed | SDK field |
|---|---|---|---|
| **Card number offset** | A fixed amount added to every card number read with this format. Used to keep numbers from two organizations apart. 0 = nothing added | 0–2,147,483,647 | `offset` |
| **Control flags** | Special reading options, see below. 0 = standard card | Only the values below | `flags` |

Flags are added together: options 2 and 8192 together are entered as 8194.

| Value | Option | Use |
|---|---|---|
| 1 | Count parity on every second bit | Special cards only |
| **2** | Do not check the facility code | H10302 uses it |
| **4** | Corporate card mode: final number = facility code × offset + card number | See §7 |
| 8 | 37-bit cards with four parity bits | Special cards only |
| 32 | 37-bit cards with two parity bits in the middle | Special cards only |
| 64 | Build the number of a 48-bit field from three parts | Special cards only |
| 128 | Mark as a special format: its event codes are 64 higher | **Do not use** before checking that our events support it |
| 256 | Read all bits in reverse order | Special cards only |
| 512 | The number is a Large Encoded ID, not the normal card number | Not planned |
| 1024 | Reverse the order of bytes (bit count must divide by 8) | Special cards only |
| 2048 | Special 37-bit parity check | Special cards only |
| 8192 | Match this format only if the card number is already on the controller | Could help when two formats have the same bit count; not tested |
| 16384 | Corporate 1000 parity check (35 and 48 bits) | Corporate 1000 cards |

Values 16, 4096 and 32768 are not allowed.

## 6. Ready formats

| | H10301 26-bit | H10304 37-bit | H10302 37-bit |
|---|---|---|---|
| Bits on the card | 26 | 37 | 37 |
| Facility code: bits / from bit | 8 / 1 | 16 / 1 | none |
| Card number: bits / from bit | 16 / 9 | 19 / 17 | 32 / 4 |
| Even parity: bits / from bit | 13 / 0 | 19 / 0 | 19 / 0 |
| Odd parity: bits / from bit | 13 / 13 | 19 / 18 | 19 / 18 |
| Control flags | 0 | 0 | 2 |
| Facility codes | 0–255 | 0–65,535 | — |
| Card numbers | 0–65,535 | 0–524,287 | 0–4,294,967,295 |

- **H10302:** the format reads only the last 32 bits of the number, as in HID's example. Numbers above 4,294,967,295 are cut
  and could repeat another card's number.
- **H10302 and H10304 together:** both have 37 bits, so one card can fit both and give two different numbers. Use only one
  of them unless it is tested.

### Example

H10301, facility code 10, card number 1234:

```text
0  00001010  0000010011010010  0
P  10        1234              P
```

- Even check, bits 0–12: two 1s, so the first parity bit is 0.
- Odd check, bits 13–25: five 1s, so the last parity bit is 0.

The command for controller 1, format 0, accepting only facility code 10:

```text
1102 0 1 0 10 0 1 0 26 13 0 13 13 8 1 16 9 0 0
```

| Values | Meaning |
|---|---|
| `1102 0` | Command, then a value that is always 0 |
| `1` | Controller number |
| `0` | Format number |
| `10` | Facility code to accept |
| `0` | Offset |
| `1` | Wiegand type (the only type we send; a removed format is sent as 0) |
| `0` | Flags |
| `26` | Bits on the card |
| `13 0` · `13 13` | Even parity · odd parity |
| `8 1` · `16 9` · `0 0` | Facility code · card number · issue code |

## 7. Keeping card numbers unique

The controller finds a card by its **final card number** only (after the offset). The facility code is not part of the card
record. The rule for L4 is in [the location plan](plans/location-structure-and-access-points.md), *Unique card numbers for L4*.

| Method | How | Uses |
|---|---|---|
| Offset per facility code | One format for each facility code. Example: 10 + 1,000,000 and 20 + 2,000,000, so card 1234 becomes 1001234 and 2001234 | One format place per facility code |
| Corporate card mode (flag 4) | One format, facility code × offset + card number. Example with offset 100,000: code 10 gives 1001234, code 20 gives 2001234 | One place for many facility codes, if it works with the facility code left empty (**test on the X1100**) |

For both, the gap must be larger than the largest card number, or the results can still repeat. For H10304 that means an offset
of at least 524,288 in corporate card mode. Large facility codes can then give a final number above 32 bits, which our software
does not support yet: check the real facility codes first.

Do not change an offset after cards are loaded: every card using that format would get a different number.

## 8. Choosing the right format

1. Ask the card supplier for the format name, facility code and number range (SANS questions S4, S32, S33).
2. Present a sample card and look in the Gateway log for the *card read* line. If no format matches, it shows the bit count
   and the raw bits in hex; compare them with the ready formats in §6.
3. Compare the result with the known number of the card. The number printed on the card may be different.
4. Add the format, then publish the controllers.
5. Present the card again. The number is now read. Until the card is added, the result is *not in card file* (5:5).

## 9. Common problems

| What you see | Likely cause |
|---|---|
| Raw bits, event 3:1 | No format matches: wrong bit count or parity, or the controller is not published |
| *Invalid facility code*, 5:3 | The card has a different facility code from the one in the format |
| *Not in card file*, 5:5 | The format reads the card, but this number is not on the controller |
| The number is not the one printed on the card | Wrong field position, wrong format with the same bit count, or the printed number is different |

## 10. Not tested yet

No X1100 has been received, so these need a real controller:

- which format the controller uses when two formats fit the same card;
- corporate card mode with the facility code left empty;
- whether events show the card number before or after the offset.

Magnetic stripe cards are supported by HID but not by our software.
