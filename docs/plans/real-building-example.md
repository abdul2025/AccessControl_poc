# Real building example — SANS Headquarters, Building A

| | |
|---|---|
| **Date** | 2026-11-25 |
| **Purpose** | A realistic deployment, from the floor plan to the controller pages and the SDK commands, using the software as it is today |
| **Related** | [`configuration-walkthrough-example.md`](configuration-walkthrough-example.md) (one controller, step by step) · [`configuration-lifecycle-explained.md`](configuration-lifecycle-explained.md) · [`../SDK_COMMANDS.md`](../SDK_COMMANDS.md) |
| **Assumptions** | VL70LF readers on **OSDP**, 9600 baud, Secure Channel off for bring-up (spec §7.1); **one reader per reader terminal** (slots 2–3 avoided until open item 14 is confirmed); held-open 5 min except the server room |

> **Data model note.** The software has **Site → Controller → SIO / Reader / Door**. There is **no Building or Floor
> entity** yet: here the site is the campus, and building / floor are carried in names (`A-G …` = Building A, ground
> floor). See [§9](#9-what-this-example-shows-is-missing) if Building / Floor / Area should become real entities.

---

## Contents

1. [The building](#1-the-building)
2. [Hardware plan](#2-hardware-plan)
3. [Wiring schedule](#3-wiring-schedule)
4. [Entering it in the software](#4-entering-it-in-the-software)
5. [What the Gateway compiles](#5-what-the-gateway-compiles)
6. [Bringing the controllers online](#6-bringing-the-controllers-online)
7. [Day-to-day result](#7-day-to-day-result)
8. [Later steps on top of this](#8-later-steps-on-top-of-this)
9. [What this example shows is missing](#9-what-this-example-shows-is-missing)

---

## 1. The building

**SANS Headquarters, Riyadh — Building A (administration), three floors.** Two comms rooms: ground floor (G) and first
floor (1).

| Floor | Door | Access | Readers | Other equipment |
|---|---|---|---|---|
| G | **Main entrance** | Staff badge in, badge out (attendance) | VL70LF IN + VL70LF OUT | Maglock, door contact |
| G | **Server room** | IT staff only, badge in and out | VL70LF IN + VL70LF OUT | Maglock, **supervised** door contact, held-open alarm after 1 min |
| G | **Lobby → office corridor** | Staff badge in; free exit | VL70LF IN | Electric strike, door contact, exit button |
| G | **Emergency exit** (east stair) | No entry from outside; push bar | — | Door contact → alarm, local sounder |
| 1 | **HR office** | HR staff | VL70LF IN | Strike, door contact, exit button |
| 1 | **Finance office** | Finance staff | VL70LF IN | Strike, door contact, exit button |
| 2 | **Executive suite** | Executives and their assistants | VL70LF IN | Strike, door contact, exit button |

7 access-controlled doors · 8 readers · 1 alarm-only door.

---

## 2. Hardware plan

Two X1100 controllers, one per comms room. Each X100 board sits near its doors and is wired back over **RS-485 port 1**
(boards on the same port need different addresses).

```
                Gateway (Windows service, TCP 3001)
                   ▲                         ▲
       IP Client   │                         │   IP Client
                   │                         │
   ┌───────────────┴──────────┐   ┌──────────┴───────────────┐
   │ SCP 11  "A-G Controller" │   │ SCP 12  "A-1 Controller" │
   │ X1100, ground comms room │   │ X1100, first-floor room  │
   │  SIO 0 internal          │   │  SIO 0 internal          │
   │   Main entrance IN / OUT │   │   HR, Finance            │
   │   Emergency exit contact │   │                          │
   │  RS-485 port 1           │   │  RS-485 port 1           │
   │   ├ SIO 1 X100 addr 0    │   │   └ SIO 1 X100 addr 0    │
   │   │  Server room IN/OUT  │   │      (2nd floor)         │
   │   └ SIO 2 X100 addr 1    │   │      Executive suite     │
   │      Lobby corridor      │   │                          │
   └──────────────────────────┘   └──────────────────────────┘
```

| Controller | SCP | Boards | Readers | Doors (ACRs) | Why this split |
|---|---|---|---|---|---|
| A-G Controller | **11** | X1100 + 2 × X100 | 5 | 3 doors = 5 ACRs | Ground-floor doors and the server room stay up even if the first-floor room loses power |
| A-1 Controller | **12** | X1100 + 1 × X100 | 3 | 3 doors = 3 ACRs | Upper floors; one cable riser to the 2nd floor |

Capacity check per X1100: ≤ 32 SIOs (16 per RS-485 port), ≤ 64 ACRs — far from the limits.

---

## 3. Wiring schedule

What the installer wires, and what the software must say. Board terminals: X1100 / X100 = IN 1–4, Tamper, AC fail,
Battery fail; Relay 1–4; READER 1–2.

### SCP 11 — A-G Controller

| Board | Terminal | Name in the software | Settings | Used by |
|---|---|---|---|---|
| SIO 0 (X1100) | READER 1 | A-G Main IN | OSDP, address 0, 9600 | Door 0 entry |
| SIO 0 | READER 2 | A-G Main OUT | OSDP, address 0, 9600 | Door 0 exit |
| SIO 0 | IN 1 | A-G Main door contact | Normally closed | Door 0 |
| SIO 0 | IN 3 | A-G Emergency exit contact | Normally closed, **monitored** | Alarm event |
| SIO 0 | Tamper | Tamper | **Monitored** | Cabinet opened |
| SIO 0 | Relay 1 | A-G Main maglock | — | Door 0 lock |
| SIO 0 | Relay 2 | A-G Emergency sounder | Pulse 10 s | Control point |
| SIO 1 (X100, port 1, addr 0) | READER 1 | A-G Server IN | OSDP, address 0, 9600 | Door 1 entry |
| SIO 1 | READER 2 | A-G Server OUT | OSDP, address 0, 9600 | Door 1 exit |
| SIO 1 | IN 1 | A-G Server door contact | Normally closed, **supervised** (end-of-line resistors) | Door 1 |
| SIO 1 | Tamper | Tamper | **Monitored** | |
| SIO 1 | Relay 1 | A-G Server maglock | — | Door 1 lock |
| SIO 2 (X100, port 1, addr 1) | READER 1 | A-G Corridor IN | OSDP, address 0, 9600 | Door 2 entry |
| SIO 2 | IN 1 | A-G Corridor door contact | Normally closed | Door 2 |
| SIO 2 | IN 2 | A-G Corridor exit button | Normally open | Door 2 |
| SIO 2 | Tamper | Tamper | **Monitored** | |
| SIO 2 | Relay 1 | A-G Corridor strike | — | Door 2 lock |

### SCP 12 — A-1 Controller

| Board | Terminal | Name | Settings | Used by |
|---|---|---|---|---|
| SIO 0 (X1100) | READER 1 | A-1 HR IN | OSDP, address 0 | Door 0 |
| SIO 0 | READER 2 | A-1 Finance IN | OSDP, address 0 | Door 1 |
| SIO 0 | IN 1 / IN 2 | A-1 HR contact / HR exit button | NC / NO | Door 0 |
| SIO 0 | IN 3 / IN 4 | A-1 Finance contact / Finance exit button | NC / NO | Door 1 |
| SIO 0 | Relay 1 / Relay 2 | A-1 HR strike / Finance strike | — | Doors 0 / 1 |
| SIO 0 | Tamper | Tamper | **Monitored** | |
| SIO 1 (X100, port 1, addr 0) | READER 1 | A-2 Executive IN | OSDP, address 0 | Door 2 |
| SIO 1 | IN 1 / IN 2 | A-2 Executive contact / exit button | NC / NO | Door 2 |
| SIO 1 | Relay 1 | A-2 Executive strike | — | Door 2 |
| SIO 1 | Tamper | Tamper | **Monitored** | |

> Each OSDP reader is alone on its terminal, so all use address 0. Two readers on one terminal would need addresses 0
> and 1 and reader slots 2–3 (HID sample evidence; open item 14).

---

## 4. Entering it in the software

### 4.1 Site

**Sites → New site:** code `HQ`, name `SANS Headquarters`, description `Riyadh campus — Building A (admin)`.

### 4.2 Controllers

| Field | SCP 11 | SCP 12 |
|---|---|---|
| Name | A-G Controller | A-1 Controller |
| SCP number | 11 | 12 |
| Model | X1100 | X1100 |
| Connection mode | IP Client | IP Client |
| Serial | *empty* (linked in §6) | *empty* |
| Time zone | UTC+3 | UTC+3 |
| Description | Building A, ground-floor comms room | Building A, first-floor comms room |

SIO 0 (internal) is created with each controller.

### 4.3 SIO boards

| Controller | SIO | Model | Port | Address | Name |
|---|---|---|---|---|---|
| 11 | 1 | X100 | RS-485 port 1 | 0 | A-G Server room board |
| 11 | 2 | X100 | RS-485 port 1 | 1 | A-G Corridor board |
| 12 | 1 | X100 | RS-485 port 1 | 0 | A-2 Executive board |

### 4.4 Inputs and relays

Per the wiring schedule (§3): rename the used points, set contact type, tick **Supervised** for the server-room
contact, tick **Monitored** for the emergency-exit contact and every Tamper, set the sounder's pulse to 10 s. Unused
points keep their catalog names (`IN 4`, `Relay 3` …).

### 4.5 Readers

Add the 8 readers of §3 (OSDP, address 0, 9600, model VL70LF).

### 4.6 Doors

**Order matters for ACR numbers.** Create the three doors of a controller **first** (entry readers only), then add the
exit readers. An exit ACR takes the lowest number not used by a door or another exit ACR, so the doors keep 0, 1, 2
and the exit ACRs follow:

| Controller | Door | Name | Entry reader | Exit reader | Lock | Contact | Exit button | Unlock | Held open | Mode | ACRs |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 11 | 0 | A-G Main entrance | A-G Main IN | A-G Main OUT | Main maglock | Main contact | — | 1–5 s | 300 s | Card only | **0** + exit **3** |
| 11 | 1 | A-G Server room | A-G Server IN | A-G Server OUT | Server maglock | Server contact | — | 1–5 s | **60 s** | Card only¹ | **1** + exit **4** |
| 11 | 2 | A-G Lobby corridor | A-G Corridor IN | — | Corridor strike | Corridor contact | Corridor exit button | 1–5 s | 300 s | Card only | **2** |
| 12 | 0 | A-1 HR office | A-1 HR IN | — | HR strike | HR contact | HR exit button | 1–5 s | 300 s | Card only | 0 |
| 12 | 1 | A-1 Finance office | A-1 Finance IN | — | Finance strike | Finance contact | Finance exit button | 1–5 s | 300 s | Card only | 1 |
| 12 | 2 | A-2 Executive suite | A-2 Executive IN | — | Executive strike | Executive contact | Executive exit button | 1–5 s | 300 s | Card only¹ | 2 |

¹ *Card and PIN* once the VL70LF's keypad is confirmed (open item 1).

The **Emergency exit** is not a door in the software: it has no reader. Its contact is a **monitored input**, so
opening it raises an event, and the sounder is a **control point** that can be pulsed.

### 4.7 Publish

Publish each controller → **v1** for SCP 11 and SCP 12. SCP numbers are now locked.

---

## 5. What the Gateway compiles

**SCP 11 — 64 configuration commands** (2 × 108, 3 × 109 off, 21 × 110, 12 × 111, 5 × 112, 4 × 113, 9 × 114,
5 × 115, 3 × 109 on), plus connection, check and finish around them. The interesting lines:

```
108 0 11 0 3 0 90 0 0                          SIO driver 0: internal port
108 0 11 1 1 -1 90 0 0                         SIO driver 1: RS-485 port 1
109 0 11 1 7 4 4 193 0 0 -1 0 1 0 0 0 3 0      SIO 1 X100, port 1, address 0 — disabled
109 0 11 2 7 4 4 193 0 0 -1 0 1 0 0 1 3 0      SIO 2 X100, port 1, address 1 — disabled
110 0 11 1 0 2 4 0                             SIO 1 input 0 'A-G Server door contact' — normally closed, supervised
110 0 11 2 1 1 2 0                             SIO 2 input 1 'A-G Corridor exit button' — normally open, exit button
112 0 11 0 0 1 0 7 1 0                         SIO 0 reader 0 'A-G Main IN' — OSDP address 0, 9600
112 0 11 0 1 1 0 7 1 0                         SIO 0 reader 1 'A-G Main OUT'
113 0 11 2 0 2 0 0 0 0                         Monitor point 2: SIO 0 input 2 'A-G Emergency exit contact'
113 0 11 11 1 4 0 0 0 0                        Monitor point 11: SIO 1 input 4 'Tamper'
114 0 11 1 0 1 10                              Control point 1: SIO 0 relay 1 'A-G Emergency sounder', pulse 10 s
115 0 11 0 1 3 0 0 0 0 1 5 1 0 0 150 -1 0 -1 0 0 0 -1 0 0 0 0 0 0 0 32 1 5 1 0 20 0 0 0 0 0
                                               Door 0 Main entrance — entry ACR 0, paired with exit ACR 3
115 0 11 3 2 0 0 1 -1 0 1 5 1 -1 0 150 -1 0 -1 0 0 0 -1 0 0 0 0 0 0 0 32 1 5 1 0 20 0 0 0 0 0
                                               Exit ACR 3 — reads only; the entry ACR opens the door
115 0 11 1 1 4 1 0 1 0 1 5 1 1 0 30 -1 0 -1 0 0 0 -1 0 0 0 0 0 0 0 32 1 5 1 0 20 0 0 0 0 0
                                               Door 1 Server room — held open 60 s = 30 × 2 s
115 0 11 2 0 -1 2 0 2 0 1 5 1 2 0 150 2 1 -1 0 0 0 -1 0 0 0 0 0 0 0 32 1 5 1 0 20 0 0 0 0 0
                                               Door 2 Lobby corridor — single ACR, exit button SIO 2 input 1
```

Point numbers: inputs are numbered across the controller — SIO 0 = 0–6, SIO 1 = 7–13, SIO 2 = 14–20 — so the
Tampers are monitor points 4, 11 and 18; relays likewise (SIO 0 = 0–3, SIO 1 = 4–7, SIO 2 = 8–11).

**SCP 12** compiles the same way: 2 × 108, 2 × 109 off, 14 × 110, 8 × 111, 3 × 112, 2 × 113 (tampers), 5 × 114,
3 × 115 (all single ACRs), 2 × 109 on = **41 commands**.

---

## 6. Bringing the controllers online

1. **Commissioning** (on site, per controller): Configuration Manager → Host Comm = IP Client, Host IP = Gateway,
   port 3001 → Apply Settings, Reboot → DIP switches off. **The installer notes each controller's serial and comms
   room** (label on the board) — this is how the two are told apart in step 2.
2. Both call in → **Available controllers** lists two rows, e.g.:

   | Serial | Model | Stored ID | Status |
   |---|---|---|---|
   | 2001843 | HID Aero X1100C | 1 | Calling now |
   | 2001907 | HID Aero X1100C | 1 | Calling now |

   Both store factory ID 1; the driver gives the second one an ID from 10000 (command 19), so they never clash.
3. **Link to existing**: 2001843 → *A-G Controller* (ground-floor room per the installer's note), 2001907 →
   *A-1 Controller*.
4. Next call-in of each: accepted (1107 / 1105 / 1116 / 302 with its own allocation) → **318** stores 11 / 12 in the
   controller → 303. From the following connection the driver uses IDs 11 and 12.
5. *(Milestone 4c)* Check, download v1, marker, flash save → **In sync (v1)**.

If the two serials were swapped by mistake, the symptom is clear: SIO 2 of "A-G" never comes online (the first-floor
controller has only one X100). Today this cannot be fixed from the UI once the controllers were matched — serials are
locked — so a **Replace controller** action is needed (§9). Until then: link carefully, using the installer's note.

---

## 7. Day-to-day result

| Event | Where it comes from | Meaning |
|---|---|---|
| Badge at **A-G Main IN** | SCP 11, **ACR 0** | Arrival (attendance IN) |
| Badge at **A-G Main OUT** | SCP 11, **ACR 3** | Departure (attendance OUT) — a different ACR, so IN and OUT never mix |
| Exit button, corridor | SCP 11, ACR 2, REX event | Free exit |
| Server door open > 60 s | SCP 11, ACR 1, held-open alarm | Alert IT |
| Emergency exit opened | SCP 11, monitor point 2, change of state | Alarm; operator may pulse control point 1 (sounder) |
| Tamper on the corridor board | SCP 11, monitor point 18 | Cabinet opened |
| Unknown card at HR | SCP 12, ACR 0, raw card event | Before step 5 every card is "unknown format" — used to discover the VL70LF card format |

---

## 8. Later steps on top of this

| Step | What gets added for Building A |
|---|---|
| 5 Card formats | The VL70LF's card layout (found from the raw events above), enabled on every ACR |
| 6 Schedules | e.g. *Office hours* Sun–Thu 07:00–17:00; *24×7* for the server room |
| 7 Access levels | *All staff*: SCP 11 ACRs 0, 3, 2 · *IT*: + ACRs 1, 4 · *HR*: SCP 12 ACR 0 · *Finance*: SCP 12 ACR 1 · *Executive*: SCP 12 ACR 2. A paired door always needs **both** its ACRs (0 + 3, 1 + 4) |
| 8 Cards | Employees' badges with their access levels; suspended during leave |
| 10 Door commands | Remote unlock (311), lock-down (308) from the controller page |

---

## 9. What this example shows is missing

| Gap | Today | Suggestion |
|---|---|---|
| **Building / Floor / Area** | Only Site; building and floor live in names (`A-G …`) | Add *Building* (under Site) and optionally *Floor*, and let doors (not controllers) carry their location — a controller often serves doors on several floors, as SCP 12 does |
| **Alarm-only door** (emergency exit) | A monitored input + a control point; no "door" object | Fine for the POC; a "monitored door" type could group contact + sounder later |
| **Replace / re-link controller** | A matched serial is locked; no UI to swap hardware | "Replace controller" action (planned in spec §3.7 rule 4) |
| **Two readers on one terminal** | Avoided here | Confirm open item 14 on the bench, then use slots 2–3 with OSDP address 1 |
| **IP Server controllers** | Gateway does not connect to them | Milestone 4a-2 |
