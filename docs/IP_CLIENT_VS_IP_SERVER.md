# IP Client vs IP Server — how the driver reaches an Aero controller

Study, 2026-12-14. Sources: HID Aero SDK Specification PLT-04238 B.5 (cited by section only — HID confidential),
X1100 installation guide PLT-04233, AeroChat sample. Local text copies of the PDFs: `docs/hid-text/` (git-ignored,
never pushed). Binding decisions stay in `PROJECT_SPEC.md` §5; this note explains *why* the two modes exist.

## 1. One protocol, two ways to open the TCP connection

The Aero protocol itself does not change between modes (SDK §5.1): the **host always polls and the controller always
replies** — every message exchange is started by the driver. The *only* thing the "connection type" decides is **who
opens the TCP socket** (the channel type "sets the connection initiator", SDK §5.1):

| | **IP Server** | **IP Client** |
|---|---|---|
| Controller role (its web page, *Host Comm → Connection Type*; SDK §18.5 cType 1 / 2) | TCP **server**: listens on port 3001 | TCP **client**: dials the host IP : port |
| Driver role (command 12 `cType`, SDK §5.3) | **4** = "TCP/IP connect to remote" — the driver dials out | **7** = "concurrent multiple inbound connections from remote" — the driver listens |
| Channels | one channel **per controller** (SDK §5.3, §5.10) | **one** listening channel (port in `cPort`) for **all** controllers |
| Who must know whose address | host must know every **controller's IP** (1013 `cCommString`, IP / DHCP host name, optional port) | controller must know the **host's IP** (set on the controller); host needs no controller IP |
| Factory default | **yes** — X1100 ships as IP Server, 192.168.0.251, port 3001, TLS if available (PLT-04233 §6) | must be set on the controller during commissioning |

Naming trap: the words describe the **controller**. "IP Client" = the controller is the client, so the *driver* is the
server (listener) — and vice versa.

## 2. What the host has to do differently

| Step | IP Server | IP Client |
|---|---|---|
| Driver start | 11, then per controller 12 (cType 4, `timer2` = reconnect interval 10–20 s) | 11 → optional **18** (IP Client defaults) → optional **19** (ID assignment, once per start) → one **12** (cType 7, port) |
| Declare the SCP | **1013 Create SCP** (ID, comm access 4 / 260, IP, poll delay, offline time) — required before connecting (SDK §5.11) | **Never send 1013.** The driver performs an implied 1013 when a controller connects (transactions disabled, poll delay 5000, address 0 — SDK §3.3.1). Sending 1013 for an ID tells the driver to stop using it for IP Client connections |
| Pre-connect config | 1116, 1107, 1105 *before* connecting (they fail while offline but let the driver decode transactions — SDK §5.11) | not possible — the SCP does not exist in the driver until the controller calls |
| Start the connection | **207 Attach SCP to channel** — "used only for IP Server" (SDK §5.5); the driver keeps retrying every `timer2` | nothing — wait for the controller to call |
| SCP ID | chosen by the host in 1013 | assigned **by the driver** on connect: the ID stored in the controller (318) if free, else first free from the 19 range (SDK §14.11). Factory controllers usually carry ID 1 |
| Accept window | none (host created it) | the host must send **1107 within `provisioning_time`** (default 15 s, max 65 s, command 18) or the driver drops the connection (SDK §14.10) |
| Transactions | off until 303 only if 1013 used 260 (= 4 + 256) | always off on connect; host sends 303 (SDK §3.3.1) |
| Daylight saving | 1116 once before connecting | **1116 again on every new connection**, before the first 302 (SDK §4.4) |
| Stop talking | 208 Detach | 208 Detach (SDK §5.1 names IP Client as the case) |
| ID report flag | — | `config_flags` bit 0 = "SCP not yet known to the driver" (cType 7 only, SDK ID report) |

After the ID report both modes are identical: 1107 → 1105 → 1116 → 302 → verify (1853 / 1851) → configure → 303.

## 3. Security — same options in both modes

TLS is negotiated *after* the clear-text ID report in both modes (SDK §15.5). Host side = extra bits on the command 12
`cType`; controller side = *Data Security* on its web page (903 field 4):

| Host `cType` IP Server / IP Client | Meaning | Controller must be set to |
|---|---|---|
| 4 / 7 | TLS if the controller offers it | TLS if Available (or None) |
| 260 / 263 | +256: TLS required | TLS Required |
| 516 / 519 | +512: verify certificate | |
| 772 / 775 | TLS required + verify | TLS Required |
| 1284 / 1287 | mutual TLS (1285 = single inbound IP Client, mutual TLS) | Mutual TLS |

A host requiring TLS + a controller set to "TLS if available" will **not** connect (SDK §15.5).

## 4. Why the IP Client choice suits SANS

| Concern | IP Server | IP Client |
|---|---|---|
| Many sites, one central host | host must reach every controller → inbound firewall / NAT rules or VPN at each site | controllers dial out to one host port → one inbound rule at the host |
| Controller IP changes (DHCP) | host record must be updated (or a DHCP host name used) | irrelevant — identified by serial from the ID report |
| Finding new controllers | impossible: no network scan in the SDK; user types the IP | automatic: every commissioned controller calls in → *Available controllers* |
| Host configuration effort | 12 + 1013 + 207 per controller, channel numbers to manage | one listener; ID range via 19 |
| Host IP changes | nothing on controllers | every controller must be re-commissioned (or use the host name option of 903) |
| Bench with a factory-fresh X1100 | works out of the box (192.168.0.251) | needs the controller set to IP Client first |
| Reconnect | driver redials every `timer2` | controller redials every *retry interval* (903 `rqIntvl`, 5 / 10 / 20 s) |

So: **IP Client** for production (spec §5.1), **IP Server** is the lab / factory-default path. Both can run in one
driver at the same time (SDK §5.3 example creates a cType 260 and a cType 7 channel together; spec §5.0).

## 5. Findings against our implementation

1. **IP Server records can be created but never connect.** The Web (`Scp`, `_ScpForm`) accepts IP Server with IP + port,
   but the Gateway only opens the IP Client listener (spec §5.4 "not implemented"); an IP Server record therefore stays
   offline forever, and if such a controller dials in as IP Client it is refused as *WrongConnectionMode*
   (`ScpProvisioningService`). Options: (a) implement §5.4 (12 / 1013 / 1116 / 1107 / 1105 / 207 per record, channel
   numbering), (b) hide / disable IP Server in the form with "not supported yet". Decision needed.
2. **Controller *connection mode* setting not in our commissioning checklist.** Command 903 shows the IP Client page
   also has a *connection mode*: **Continuous** or **On-demand** (`connMode`), plus a retry interval. HID does not
   describe On-demand further; for us the controller must stay connected → add "Connection mode: Continuous" to the
   spec §5.2 table and §5.2.1 checklist (bench: confirm the label on the X1100 page).
3. **cType 1285** (IP Client, single inbound, mutual TLS) appears only in SDK §15.5.1; not in our §5.3 list — no
   impact (we use 7), noted for completeness.
4. Everything else in spec §5.0–§5.4 matches the SDK: no 1013 for IP Client, 19 range 10000–10999, 1116 before 302
   on every connection, 303 after verify, 207 only for IP Server, 260 for IP Server comm access.
