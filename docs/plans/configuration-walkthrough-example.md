# Configuration walkthrough — one controller, end to end

| | |
|---|---|
| **Date** | 2026-11-25 |
| **Spec** | `docs/PROJECT_SPEC.md` §3.7, §5.0, §6, §7 |
| **Related** | [`configuration-lifecycle-explained.md`](configuration-lifecycle-explained.md) (why each stage exists) · [`../SDK_COMMANDS.md`](../SDK_COMMANDS.md) (every command) · [`step-4-sdk-commands.md`](step-4-sdk-commands.md) §6 (translation rules) |
| **State of the software** | Steps 1–11 built (11 bench pending); step 12 = milestone 4c |

A worked example of everything the software does today, from an empty database to a controller that is accepted
and ready for its configuration download. The command lines are what the compiler produces for this data.

---

## The example

**SANS HQ, main entrance.** One X1100 and one X100 board; one door with a VL70LF **IN** and a VL70LF **OUT** reader
(OSDP), a door contact, an exit button and a lock relay; a siren on a spare relay.

---

## Before the software: commissioning (manual, on site)

The technician opens the X1100 **Configuration Manager**: Host Comm = **IP Client**, Host IP = the Gateway server,
port **3001**, TLS if available → Accept → Apply Settings, Reboot → all DIP switches off (spec §5.2.1).
**Our software starts after this reboot** (spec §5.0).

---

## Step 1 — Site

**Sites → New site:** code `HQ`, name `SANS headquarters`.

## Step 2 — Controller (SCP)

**Controllers → New controller**

| Field | Value | Why |
|---|---|---|
| Site | SANS headquarters | |
| Name | HQ Main Entrance | |
| SCP number | **10** | 1–9999; 10000+ is the driver's fallback range (command 19) |
| Model | X1100 | |
| Connection mode | **IP Client** | the controller calls the Gateway, so it can be discovered |
| Serial number | *(empty)* | filled by linking (step 10), or typed now to pre-register |
| Time zone | UTC+3 | becomes `gmt_offset −10800` in 1107; fixed after creation |

Saved automatically:

- **SIO 0**, the X1100's internal board (model 196): inputs IN 1–4, Tamper, AC fail, Battery fail; Relays 1–4;
  4 reader slots.
- The memory allocation: 60,000 events, 100,000 cards, 32 access levels per card.

## Step 3 — SIO boards

**Controller page → SIO panels → Add SIO:** number **1**, model **X100**, RS-485 **port 1**, address **0**, name
`Door board`. Its 7 inputs and 4 relays are created from the hardware catalog.

## Step 4 — Inputs and relays (SIO 0)

| Point | Name | Settings |
|---|---|---|
| IN 1 | Door contact | Normally closed |
| IN 2 | Exit button | Normally open |
| Tamper | Tamper | **Monitored** (report changes as events) |
| Relay 1 | Door lock | used by the door (step 6) |
| Relay 2 | Siren | pulse 5 s |

## Step 5 — Readers

**Readers & doors → Add reader**

| SIO / reader | Name | Interface | OSDP address | Baud | Secure channel |
|---|---|---|---|---|---|
| SIO 0 / reader 0 (READER 1 terminal) | Main IN | OSDP, VL70LF | 0 | 9600 | off for bring-up |
| SIO 0 / reader 1 (READER 2 terminal) | Main OUT | OSDP, VL70LF | 0 | 9600 | off |

## Step 6 — Door

**Add door:** number **0**, name `Main entrance`; entry reader `Main IN`, exit reader `Main OUT`; lock relay
`Door lock`; door contact `Door contact`; exit button `Exit button`; unlock 1–5 s; held-open **300 s**; mode
**Card only**.

Because the door has an exit reader, it automatically gets a paired **exit ACR 1** (lowest free number); the door
row shows "ACR 0 / 1".

## Step 7 — Publish

**Publish configuration** → **version 1** is frozen as a snapshot; SCP number 10 is now locked. Later edits show
*Unpublished changes* until published again.

## Step 8 — The Gateway compiles (~5 s)

**Commands (v1)** page:

**1. Connection** (every call-in)

```
1107 0 10 0 0 0 0 3 60000 32 615 388 64 255 1000 1000 -10800 0 255 100 0 10000 0 1 0 0
1105 0 10 100000 32 68 1 1 2 2 0 0 1 1 1 0 0 5 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 15 15 10 1 0
1116 10 2000 1 1 0 0 0 2000 1 2 0 0 0
302 10
```

**2. Check:** `1853 10 …`, `1851 10 …` (values still open — open item D2)

**3. Configuration — this version**

```
108 0 10 0 3 0 90 0 0                          SIO driver 0: internal port
108 0 10 1 1 -1 90 0 0                         SIO driver 1: RS-485 port 1
109 0 10 0 7 4 4 196 0 0 -1 0 0 0 0 0 3 0      SIO 0 X1100 internal — disabled while configuring
109 0 10 1 7 4 4 193 0 0 -1 0 1 0 0 0 3 0      SIO 1 X100, port 1, address 0 — disabled
110 0 10 0 0 0 4 0                             SIO 0 input 0 'Door contact' — normally closed
110 0 10 0 1 1 2 0                             SIO 0 input 1 'Exit button' — normally open, debounce 2
…                                              (one 110 per input: 7 on SIO 0, 7 on SIO 1)
111 0 10 0 0 0                                 SIO 0 relay 0 'Door lock'
…                                              (one 111 per relay: 4 + 4)
112 0 10 0 0 1 0 7 1 0                         SIO 0 reader 0 'Main IN' — OSDP address 0, 9600
112 0 10 0 1 1 0 7 1 0                         SIO 0 reader 1 'Main OUT' — OSDP address 0, 9600
113 0 10 4 0 4 0 0 0 0                         Monitor point 4: SIO 0 input 4 'Tamper'
114 0 10 1 0 1 5                               Control point 1: SIO 0 relay 1 'Siren', pulse 5 s
…                                              (every relay that is not a door lock)
115 0 10 0 1 1 0 0 0 0 1 5 1 0 0 150 0 1 -1 0 0 0 -1 0 0 0 0 0 0 0 32 1 5 1 0 20 0 0 0 0 0
                                               Door 0 — entry ACR 0, paired with exit ACR 1; held open 300 s = 150 × 2 s
115 0 10 1 2 0 0 1 -1 0 1 5 1 -1 0 150 -1 0 -1 0 0 0 -1 0 0 0 0 0 0 0 32 1 5 1 0 20 0 0 0 0 0
                                               Exit ACR 1 — reads only; strike / contact / REX not used (−1)
109 0 10 0 7 4 4 196 0 0 -1 1 0 0 0 0 3 0      SIO 0 — enabled
109 0 10 1 7 4 4 193 0 0 -1 1 1 0 0 0 3 0      SIO 1 — enabled
```

How the key values come about:

| Value | Rule |
|---|---|
| `osdp_flags 1` | 9600 baud (code 1) + address 0 × 32 + no Secure Channel |
| `icvt_num` 0 / 1 | normally closed / normally open, not supervised |
| debounce 2 on input 1 | exit buttons get 2, everything else 4 |
| Monitor point 4, control point 1 | position of the input / relay among **all** inputs / relays of the controller |
| `access_cfg` 1 / 2, `pair_acr_number` 1 / 0 | paired entry / exit ACRs (SDK §8.1.3) |
| `dc_held 150` | 300 s ÷ 2 (2-second units) |
| `cd_format 0` | no card formats until step 5 |

**4. Finish:** `1852 10 … v1 <hash>` → `211 10 … 4` → `211 10 … 5` → `303 10 -2`

## Step 9 — The controller calls in

The X1100 (serial **2001843**, factory SCP ID **1**) calls the Gateway. Its serial is on no record → it appears under
**Available controllers** as *Calling now*, and is **not accepted**. It keeps calling back every few seconds.

## Step 10 — Link

**Available controllers → Link to existing → HQ Main Entrance.** Serial 2001843 is written onto SCP 10. (Alternative:
**Create controller** opens the new-controller form with the serial already filled in.)

## Step 11 — Accept

On its next call-in the Gateway finds the serial and:

1. sends **1107 → 1105 → 1116 → 302** with SCP 10's allocation (to the driver ID of this session);
2. records it **online** and matched — the serial is now locked;
3. sends **318**, because the controller stores 1 instead of 10 — from its next connection the driver gives it ID 10;
4. sends **303 −2** — events start flowing.

## Step 12 — Download (milestone 4c, not built yet)

1853 / 1851 check → the configuration commands above, one at a time, each waiting for OK → 1852 marker → 211 flash
save. The page then shows **In sync (v1)**, or **Failed** with the command that got a NAK.

---

## Status per step

| Step | Status |
|---|---|
| 1–7 Site, controller, SIOs, points, readers, door, publish | ✅ built |
| 8 Compile and Commands page | ✅ built |
| 9–11 Discovery, link, acceptance, 318 | ✅ built, bench pending |
| 12 Check, download, marker, flash, sync status | ❌ milestone 4c |
| IP Server controllers (the Gateway connecting to them) | ❌ not built (4a-2) |
