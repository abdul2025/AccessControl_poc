# HID Aero SDK commands used by this project

| | |
|---|---|
| **Date** | 2026-11-25 |
| **Scope** | Every SDK command the POC sends or plans to send to the HID Aero driver / X1100, with what it does and the values we use |
| **Binding reference** | `docs/PROJECT_SPEC.md` (§5 startup, §6 configuration, §7 access control, §8 status / control) |
| **Detail** | Translation rules: [`plans/step-4-sdk-commands.md`](plans/step-4-sdk-commands.md) §6 · Lifecycle: [`plans/configuration-lifecycle-explained.md`](plans/configuration-lifecycle-explained.md) |
| **Sources** | HID Aero SDK Specification PLT-04238 (HID confidential — paraphrased here, never quoted) · Getting Started guide ch. 03–05 · HID `aero_config_files` samples · AeroChat sample · wrapper `HIDAeroWrap64.dll` 4.7.1.32 (SDK package 4.7.1.41) |

**Status legend:** ✅ sent by the Gateway today · 🧪 built and shown on the Commands page, sent from milestone 4c ·
⏳ planned (step / milestone named) · ⛔ deliberately not used.

**HID string form.** Commands below are written the way HID documents them: the command number followed by the
structure's fields in order, e.g. `108 0 1234 0 3 0 90 0 0`. The Gateway posts the same values as wrapper structures
(`scpCfgCmndEx`); the Commands page text is generated from those structures (`AeroCommandText`).

---

## Contents

1. [Quick reference](#1-quick-reference)
2. [Driver start and stop](#2-driver-start-and-stop)
3. [Accepting a controller connection](#3-accepting-a-controller-connection)
4. [Checking what the controller already holds](#4-checking-what-the-controller-already-holds)
5. [Hardware configuration (108–115)](#5-hardware-configuration-108115)
6. [Finishing a download](#6-finishing-a-download)
7. [Access control data (steps 5–8)](#7-access-control-data-steps-58)
8. [Status requests](#8-status-requests)
9. [Door and point control (step 10)](#9-door-and-point-control-step-10)
10. [IP Server mode (lab only)](#10-ip-server-mode-lab-only)
11. [Commands we do not use](#11-commands-we-do-not-use)
12. [Replies the Gateway reacts to](#12-replies-the-gateway-reacts-to)

---

## 1. Quick reference

| Cmd | Name | Wrapper | Purpose (one line) | When | Status |
|---|---|---|---|---|---|
| **11** | System Level Specification | `CC_SYS` | Size the driver: how many channels and controllers | Driver start | ✅ |
| **12** | Create Channel | string | Open the IP Client listener (TCP 3001) | Driver start | ✅ |
| **18** | Set IP Client Defaults | — | Driver timers incl. how long it waits for 1107 | Optional, after 11 | ⛔ defaults kept |
| **19** | IP Client ID Assignment | — | Range the driver uses for IP Client SCP IDs when the programmed one is taken | Driver start, once | ✅ range 10000–10999 (4a) |
| **203** | Shutdown | string | Close channels and stop the driver | Driver stop | ✅ |
| **1107** | SCP Device Specification | `CC_SCP_SCP` | Controller memory layout + GMT offset; **accepts** the connection | Every connect, within 15 s | ✅ |
| **1105** | Access Database Specification | `CC_SCP_ADBS` | Card record layout and card capacity | Right after 1107 | ✅ |
| **1116** | Daylight Saving | `CC_SCP_DAYLIGHT` | DST table (none for Saudi Arabia) | Before the first 302 | ✅ |
| **302** | Time Set | `CC_TIME` | Set the controller clock to host UTC | Every connect | ✅ |
| **318** | Set SCP ID | `CC_SCPID` | Program our SCP number into the controller | After acceptance, when the stored ID differs from the record (first call-in after linking) | ✅ (4a) |
| **1853** | Structure Status Request | `CC_STRSRQ` | Read the controller's memory allocations | After accept | ⏳ 4c |
| **1851** | Memory Read | `CC_READ` | Read our config marker from Remote Memory Storage | After accept | ⏳ 4c |
| **108** | SIO Communication Driver | `CC_MSP1` | One serial driver per SIO port in use | Configuration download | 🧪 |
| **109** | SIO | `CC_SIO` | Declare an SIO board (sent disabled, then enabled) | Configuration download | 🧪 |
| **110** | Input | `CC_IP` | Input circuit type and debounce | Configuration download | 🧪 |
| **111** | Output | `CC_OP` | Declare a relay | Configuration download | 🧪 |
| **112** | Reader | `CC_RDR` | Reader interface (OSDP / Wiegand), LED, keypad | Configuration download | 🧪 |
| **113** | Monitor Point | `CC_MP` | Report changes of state of an input | Configuration download | 🧪 |
| **114** | Control Point | `CC_CP` | Make a non-door relay controllable | Configuration download | 🧪 |
| **115** | ACR (door) | `CC_ACR` | Link reader + lock + contact + exit button into a door | Configuration download | 🧪 |
| **1852** | Remote Memory Storage write | `enCcRMS` | Write our config marker (version + command hash) | After a successful download | ⏳ 4c |
| **211** | Dual Port Control | `CC_DUALPORTCONTROL` | Save configuration (4) and card database (5) to flash | After 1852 | ⏳ 4c |
| **303** | Transaction Index | `CC_TRANINDEX` | Turn on event reporting from the last reported event | End of every connect | ✅ |
| **1102** | Card Format | — | Card bit layout (needed to decode badges) | Step 5 | ⏳ |
| **1104** | Holiday | — | Holiday dates | Step 6 | ⏳ |
| **3103** | Time Zone | — | Schedules (time intervals + day mask) | Step 6 | ⏳ |
| **2116** | Access Level | — | Which ACRs, at which time zone | Step 7 | ⏳ |
| **8304** | Card Add / Update | — | Add, update, suspend or activate a card | Step 8 | ⏳ |
| **3305** | Card Delete | — | Remove a card | Step 8 | ⏳ |
| **401** | ID Report request | — | Identity: serial, firmware, MAC, cards stored | Status page | ⏳ 4d |
| **402** | Transaction log status | — | Event buffer usage | Status page | ⏳ 4d |
| **403** | SIO driver status | — | Status of each 108 driver | Bench / status | ⏳ 4d |
| **404** | SIO status | — | Each SIO online / offline, model, firmware, tamper / power | Status page | ⏳ 4d |
| **405 / 406** | Monitor / control point status | — | Current state of inputs / relays | Status page | ⏳ 4d |
| **407** | ACR status | — | Door / reader state, OSDP reader identity | Status page | ⏳ 4d |
| **900** | Read web configuration | — | Read network (2) / host comm (3) settings — display only | Status page | ⏳ 4d |
| **311** | Momentary Unlock | — | Remote door open | Step 10 | ⏳ |
| **307** | Control Point command | — | Relay on / off / pulse | Step 10 | ⏳ |
| **308** | ACR Mode | — | Change a door's mode (locked, card only…) | Step 10 | ⏳ |
| **334** | Temporary ACR Mode | — | Mode change for a limited time | Step 10 | ⏳ |
| **315** | ACR LED mode | — | Reader LED behaviour | Step 10 | ⏳ |
| **1013** | Create SCP | — | Gateway connects to a controller's IP (IP Server) | IP Server only | ⏳ lab |
| **207** | Attach SCP | — | Attach an IP Server controller to its channel | IP Server only | ⏳ lab |
| **301** | Reset SCP | — | Wipe the controller's database | Explicit "Re-initialize" only | ⏳ not in POC |
| **209** | Config Save | `CC_CONFIGSAVE` | Save the driver configuration to a file | — | ⛔ (211 used instead; open item D3) |
| **902 / 903 / 913** | Network write / reboot | — | Change network settings / reboot | — | ⛔ |

---

## 2. Driver start and stop

Our software starts **after** the X1100 Configuration Manager step (Host Comm set, Apply Settings, Reboot — manual,
spec §5.2.1). From there a **channel is always required**: one shared listener for IP Client (controllers that call in
are *discovered*), one channel per controller for IP Server (entered with its IP — no discovery). Both modes can run in
the same driver: HID's own command-12 example creates an IP Server and an IP Client channel side by side (spec §5.0).

Sent by `DriverLifetimeService` / `AeroDriver` (Infrastructure.Aero). They talk to the **driver**, not to a controller.
Order: **11** → **19** (planned, 4a) → IP Server channels if any (12 / 1013 / … / 207) → **12** IP Client listener.

### 11 — System Level Specification ✅

Limits how many channels (`nPorts`) and controllers (`nScps`) the driver may create; suggested **512** each. The values of
11, 19 and 12 are saved on the Web's Gateway driver page; without them the Gateway does not start (spec §5.3).

```
11 512 512 0 0 1 0 0 0 0 0
```

### 12 — Create Channel ✅

Opens the listening channel the X1100s call into (IP Client mode).

| Field | Value | Meaning |
|---|---|---|
| channel id | 44 | Number of the listener channel |
| type | 7 | IP Client, TLS if the controller accepts it (263 = TLS required, 775 / 1287 with certificates) |
| port | 3001 | TCP port |
| reply timeout | 3000 ms | wait for a controller reply |
| retry interval | 10000 ms | reconnect attempts |

```
012 44 7 3001 0 3000 10000 "" 0
```

### 19 — Set IP Client ID Assignment ✅ (4a; spec open item 16 — option A)

Tells the driver **which SCP ID to give a controller that calls in** (IP Client mode). Every connected controller needs
an SCP ID in the driver — all commands and events use it — and in IP Client mode the driver, not the host, picks it:

1. It first tries the ID **stored in the controller** (written there by 318).
2. If that ID is **already in use**, it takes the **first free ID** — by default searching from **1**.

Factory-new controllers carry ID **1**, so without 19 a stranger controller can end up holding, for example, SCP 5 while
our real SCP 5 is offline — and a later 1013 for an IP Server controller with that number would conflict.

| Setting | Meaning |
|---|---|
| Range (low – high, 1–16383) | Where the driver searches when the controller's own ID is taken. Must hold **more IDs than `nScps`** of command 11 (512 for us) |
| Decrement | Search downward from the top of the range instead of upward |
| No re-use | Use every ID in the range once before re-using one |
| No Hw ID | Ignore the ID stored in the controller; always take one from the range (318 then has no effect) |

Sent **once, at driver start, right after 11**; it cannot be changed without restarting the driver.

**Our use (option A, sent by `AeroDriver.Start` since 4a):** default flags, range **10000–10999**, and controller records limited to SCP numbers
**1–9999** (`Scp.MaxScpNumber` lowered from 16383). Result: a linked controller gets its record's number (via 318);
an unknown or factory-new controller whose ID is taken gets ≥ 10000 and can never take a record's number. The
alternative (No Hw ID) avoids all collisions but driver IDs then never match record numbers. Either way the Gateway
identifies a controller by **serial** and addresses it by its **session's driver ID** (spec §5.0).

### 203 — Shutdown ✅

Closes all channels on Gateway stop. Sent as a string (no wrapper enum entry).

---

## 3. Accepting a controller connection

An X1100 in IP Client mode connects and sends its **ID report**. The driver detaches it unless **1107 arrives within
~15 s**, and 1105 must come right after 1107. Since milestone 4a the Gateway's `ControllerProvisioningService`
decides by serial (spec §5.0):

| Serial | What happens |
|---|---|
| On no controller record | Listed under **Available controllers**, **not accepted**; it calls back every few seconds |
| Rejected by a user | Ignored |
| On an IP Client record | 1107 → 1105 → 1116 → 302 with **that record's** allocation and GMT offset, sent to the session's driver ID → 318 if the stored ID differs → 303 −2 |
| On an IP Server record | Not accepted; logged (Host Comm setting and record disagree) |

`ControllerAcceptance` (Infrastructure.Aero) only posts the commands; the decision needs the database and lives in
the Gateway.

### 1107 — SCP Device Specification ✅

Allocates the controller's memory and **accepts the connection**. Sets the GMT offset used to stamp events.

| Field | Value | Note |
|---|---|---|
| number | SCP number | |
| nMsp1Port | 3 | internal port + RS-485 port 1 + port 2 |
| nTransactions | 60000 | event buffer (HID recommends ≥ 60000) |
| nSio / nMp / nCp / nAcr | 32 / 615 / 388 / 64 | X1100 maxima |
| nAlvl / nTz / nHol | 255 / 255 / 100 | access levels, time zones, holidays |
| nTrgr / nProc | 1000 / 1000 | triggers, procedures |
| gmt_offset | −10800 | −(UTC offset) in seconds; Saudi Arabia UTC+3 |
| nDstID | 0 | no daylight saving |
| nTranLimit | 10000 | unreported event limit |

```
1107 0 1 0 0 0 0 3 60000 32 615 388 64 255 1000 1000 -10800 0 255 100 0 10000 0 1 0 0
```

⚠ Changing any of these on a configured controller needs **301 Reset** first, which erases it (spec §3.7 rule 4a).

### 1105 — Access Database Specification ✅

Defines the card record (and therefore how many cards fit).

| Field | Value | Note |
|---|---|---|
| nCards | controller allocation (default 100000) | |
| nAlvl | access levels per card (default 32) | removes IDCube's 8-per-card limit |
| nPinDigits | 68 | encoded: 4-byte card number, 4 PIN digits, no duress |
| issue code / APB location / use limit / timed APB | 1 | |
| activation / deactivation date | 2 | date and time |
| host response / escort / multi-card timeouts | 5 / 15 / 15 s | |

### 1116 — Daylight Saving ✅

Required before the first 302 on a new connection. Saudi Arabia has no DST, so one entry entirely in the past is sent.

```
1116 <scp> 2000 1 1 0 0 0 2000 1 2 0 0 0
```

### 302 — Time Set ✅

Sets the controller clock to the host's UTC (`custom_time 0`). The clock difference from the ID report is logged first.

```
302 <scp>
```

### 318 — Set SCP ID ✅ (4a)

Programs the record's SCP number into the controller, so the driver gives it that ID on later connections. Sent once
when a controller is adopted, or when its reported ID differs from the record. Whether it takes effect only after a
reconnect is open item 12 / D4.

```
318 <current scp id> <new scp id>
```

### 303 — Transaction Index ✅

Event reporting is always off after an IP Client connect. `-2` = resume from the last event already reported, so no
event is lost across disconnects. Sent **last**, after any configuration download.

```
303 <scp> -2
```

---

## 4. Checking what the controller already holds

Milestone 4c. Lets the Gateway skip the download when nothing changed (spec §3.7 rule 3).

### 1853 — Structure Status Request ⏳ 4c

Reads the controller's current memory allocations. If they differ from 1107 / 1105, nothing is downloaded and the
status becomes *Failed: re-initialize required*.

### 1851 — Memory Read ⏳ 4c

Reads our **config marker** (published version + command hash) from Remote Memory Storage, an area the controller
keeps for the host. Same marker as the published version → *UpToDate*, nothing is sent. Reply layout: open item D2;
until confirmed, an unreadable marker means "full download".

---

## 5. Hardware configuration (108–115)

Built by `ScpConfigurationCompiler` from a published snapshot and shown on the Commands page (milestone 4b-2). Sent one
at a time from milestone 4c, each waiting for OK / NAK, stopping at the first failure. **Order matters:**

```
108 per port → 109 (disabled) → 110 → 111 → 112 → 113 → 114 → 115 → 109 (enabled)
```

Examples below are real compiled lines for SCP 1234.

### 108 — SIO Communication Driver 🧪

One serial driver per port that has an SIO. Driver numbers are fixed so they never change between versions.

| Our port | msp1_number | port_number | baud_rate |
|---|---|---|---|
| Internal (X1100's own board) | 0 | 3 | 0 (not used) |
| RS-485 port 1 | 1 | 1 | −1 (driver default) |
| RS-485 port 2 | 2 | 2 | −1 |

Reply time 90 ms, protocol 0 (X-series boards).

```
108 0 1234 0 3 0 90 0 0      SIO driver 0: internal port
108 0 1234 1 1 -1 90 0 0     SIO driver 1: RS-485 port 1
```

### 109 — SIO 🧪

Declares a board: model code, number of inputs / relays / reader slots, driver and RS-485 address. Sent **disabled**
first and **enabled** at the end, so half-configured points do not raise false alarms.

| Model | Code | Inputs | Relays | Reader slots |
|---|---|---|---|---|
| X1100 internal | 196 | 7 | 4 | 4 |
| X100 | 193 | 7 | 4 | 4 |
| X200 | 194 | 19 | 2 | 0 |
| X300 | 195 | 5 | 12 | 0 |

`ser_num_high` −1 (do not check the board serial), `e_max` 3 (retries before offline).

```
109 0 1234 0 7 4 4 196 0 0 -1 0 0 0 0 0 3 0     SIO 0 'Internal I/O' — disabled while configuring
109 0 1234 0 7 4 4 196 0 0 -1 1 0 0 0 0 3 0     SIO 0 'Internal I/O' — enabled
```

### 110 — Input 🧪

Circuit type (`icvt_num`) from contact type + supervision, and debounce.

| Contact | Supervised | icvt_num |
|---|---|---|
| Normally closed | No | 0 |
| Normally open | No | 1 |
| Normally closed | Yes | 2 |
| Normally open | Yes | 3 |

Debounce 4; **2 for exit buttons**. Hold time 0. The last three inputs of every board are Tamper, AC fail, Battery fail.

```
110 0 1234 0 0 0 4 0     SIO 0 input 0 'Door 1 sensor' — normally closed
110 0 1234 0 1 1 2 0     SIO 0 input 1 'Door 1 REX' — normally open, exit button
```

### 111 — Output 🧪

Declares a relay. Mode 0 = normal while online, no change while offline.

```
111 0 1234 0 0 0     SIO 0 relay 0 'Door 1 lock'
```

### 112 — Reader 🧪

| Interface | dt_fmt | keypad_mode | led_drive_mode | osdp_flags |
|---|---|---|---|---|
| **OSDP** | 1 | 0 | 7 | baud code + address × 32 + 128 if Secure Channel |
| **Wiegand** (fallback) | 1 | 2 with keypad, else 0 | 1 | 0 |

OSDP baud codes: 9600 = 1 · 19200 = 2 · 38400 = 3 · 115200 = 4 · 57600 = 5 · 230400 = 6.
Example: address 1, 9600, Secure Channel → 1 + 32 + 128 = **161**.

```
112 0 1234 0 0 1 2 1 0 0     SIO 0 reader 0 'Door 1 reader' — Wiegand with keypad
112 0 1234 0 0 1 0 7 1 0     (OSDP address 0, 9600 baud)
```

Reader slots 2–3 are most likely the second OSDP device (address 1) on each reader terminal (HID sample; open item 14).

### 113 — Monitor Point 🧪

Only for inputs marked *Monitored*: makes the controller report their changes of state. Number = position of the input
among **all** inputs of the controller (by SIO, then input), so it never changes when other inputs are toggled.
`lf_code` 0 = log every change.

```
113 0 1234 4 0 4 0 0 0 0     Monitor point 4: SIO 0 input 4 'Tamper'
```

### 114 — Control Point 🧪

Only for relays that are **not** door locks (door locks are driven by their ACR). Number = position among all relays.
Default pulse in seconds from the relay settings.

```
114 0 1234 1 0 1 1     Control point 1: SIO 0 relay 1 'Aux relay (Relay 2)', pulse 1 s
```

### 115 — ACR (door) 🧪

Links a reader, lock relay, door contact and exit button into one access-controlled door.

| Field | Value |
|---|---|
| acr_number | door number (entry ACR) |
| access_cfg / pair_acr_number | 0 / −1 single door · **1 / exit ACR** entry of a paired door · **2 / entry ACR** exit ACR |
| rdr_sio / rdr_number | entry reader (exit reader on the exit ACR) |
| strk_*, door_*, rex0_* | lock relay, door contact, exit button; not used = SIO −1, number 0 (always on the exit ACR) |
| strike_t_min / max | door lock times (s) |
| strike_mode | 1 = re-lock when the door opens |
| dc_held | held-open seconds **÷ 2** (2-second units, rounded up) |
| cd_format | 0 until step 5 (raw card events for format discovery) |
| actl_flags | 32 (filter) |
| offline_mode | 1 (guide value; policy open — open item 6) |
| default_mode | 2 unlocked · 3 locked · 5 card only · 7 card and PIN · 8 card or PIN |
| default_led_mode / apb_delay | 1 / 20 |

A door with an exit reader becomes **two paired ACRs**: the entry ACR controls the door; the exit ACR only reads and
passes its requests to the entry ACR, so IN and OUT events carry different ACR numbers.

```
115 0 1234 0 0 -1 0 0 0 0 1 5 1 0 0 5 0 1 -1 0 0 0 -1 0 0 0 0 0 0 0 32 1 5 1 0 20 0 0 0 0 0
    Door 0 'Door 1' — ACR 0; CardOnly, held open 10 s = 5 × 2 s
```

---

## 6. Finishing a download

Milestone 4c. Sent only when **every** configuration command came back OK, in this order.

### 1852 — Remote Memory Storage write ⏳ 4c

Writes our config marker (version + command hash) into the controller. Written **last** on purpose: a failed or
interrupted run leaves the old marker, so the next connection downloads again. Structure: open item D2.

### 211 — Dual Port Control ⏳ 4c

Saves to flash so the configuration and marker survive a power cycle: command **4** = configuration, **5** = card
database. (209 Config Save is the alternative under review — open item D3.)

### 303 — Transaction Index

See [§3](#303--transaction-index-). Always the final command of a connection, whatever the outcome.

---

## 7. Access control data (steps 5–8)

Same publish → compile → apply pipeline, appended after 115 in the command list.

| Cmd | Name | What it carries | Step |
|---|---|---|---|
| **1102** | Card Format | Bit layout of a badge (length, facility code, card number, parity). Up to 8 formats per ACR (`cd_format` bitmap). A new card's format is discovered from raw 3:1 events first. | 5 |
| **1104** | Holiday | Holiday dates and their type mask | 6 |
| **3103** | Time Zone | Up to 12 intervals with day masks (holiday bits included). Time zone 0 = none, 1 = 24×7 | 6 |
| **2116** | Access Level | Per ACR the time zone that applies (0 = no access). A paired door needs **both** its ACRs | 7 |
| **8304** | Card Add / Update | Card number, PIN, access levels, activation / deactivation dates, active flag (suspend during leave). Needs firmware ≥ 1.30.0 | 8 |
| **3305** | Card Delete | Removes a card | 8 |

---

## 8. Status requests

Read-only; results shown on the controller page (milestone 4d).

| Cmd | Returns |
|---|---|
| **401** | ID report: serial, firmware, MAC, cards stored / capacity |
| **402** | Transaction log: buffer usage, oldest / newest event |
| **403** | Status of each SIO communication driver (108) |
| **404** | Each SIO: `com_status` (5 = online), model, serial, firmware, tamper and power state |
| **405 / 406** | Monitor point / control point state |
| **407** | Each ACR: mode, reader online / offline, door / lock / exit button state, OSDP reader identity (vendor, model, serial, firmware) — detects "online but not reading" |
| **900** | Web configuration, read type 2 = network, 3 = host comm — **display only** |

---

## 9. Door and point control (step 10)

Sent immediately through the outbox, not versioned.

| Cmd | Does | Resulting event |
|---|---|---|
| **311** | Momentary unlock (remote door open) | 8:5 host-initiated |
| **307** | Control point on / off / pulse | 7:x change of state |
| **308** | Set door mode (locked, card only, card and PIN …) | — |
| **334** | Temporary door mode | — |
| **315** | Reader LED mode | — |

---

## 10. IP Server mode (lab only)

The Gateway connects to the controller instead (spec §5.4).

| # | Cmd | Note |
|---|---|---|
| 1 | **11** | `nPorts` = `nScps` |
| 2 | **12** | type 4 (IP Server), one channel per controller: `012 257 4 0 0 3000 15000 "" 0` |
| 3 | **1013** Create SCP | Controller IP (`"<ip>.<port>"` if not 3001); 260 = connect with events off until verified. Also reserves that SCP ID against IP Client use |
| 4 | **1116, 1107, 1105** | **Before** 207; failures while offline are expected |
| 5 | **207** Attach SCP | `0207 <scp> 257 0` |
| 6 | then as IP Client | 1107, 1105, 302, check, configure, 303 |

**Never send 1013 in IP Client mode** — it stops the driver from using that ID for IP Client connections.

**Mixed mode:** IP Server channels run alongside the IP Client listener in the same Gateway (one command 11; channel
IDs never 44). IP Server is not implemented in the Gateway yet.

---

## 11. Commands we do not use

| Cmd | Why not |
|---|---|
| **18** | Driver defaults are fine (15 s provisioning time) |
| **301** Reset SCP | Erases the controller's database and unreported events; only for a future, explicitly confirmed "Re-initialize controller" |
| **902 / 903 / 913** | Network changes are commissioned by hand on the controller: a wrong value makes it unreachable (spec §5.2.1) |
| **209** Config Save | 211 is used instead (open item D3) |

---

## 12. Replies the Gateway reacts to

| Reply | Meaning | Gateway action |
|---|---|---|
| Comm Status | Controller connected / disconnected | Start or end the session; mark online / offline |
| ID Report | Serial, model, firmware, MAC, programmed SCP ID, clock | Identify by serial → accept (1107…) or list as *Pending* |
| Command Status | OK for a posted command (matched by tag) | Next command in the run |
| NAK | Controller rejected a command, with a reason | Stop the run, status *Failed*, show command + reason |
| Transaction | An event (3:1 raw card, 5:x access, 7:x change of state, 8:x REX, 9:x door …) | Store in `AccessEvents` (step 9) |
