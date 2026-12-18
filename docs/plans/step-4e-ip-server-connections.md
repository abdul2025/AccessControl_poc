# Step 4e — IP Server connections (the Gateway connects to the controller)

Added 2026-12-14. Spec §5.0, §5.4; study `docs/IP_CLIENT_VS_IP_SERVER.md`. Why now: the first POC customer runs its
controllers as **IP Server** today; taking them over without re-commissioning each one needs this mode. IP Client stays
as it is — both run in the same driver (SDK §5.3.2, spec §5.0).

## 1. What it delivers

- An **IP Server** controller record (IP / host name + port, already in the Web since step 2) is connected by the
  Gateway: **12** (own channel) → **1013** (SCP = record number, comm access 260) → **1116 / 1107 / 1105** (pre-connect)
  → **207** attach. The driver keeps redialling every `timer2` until the controller answers.
- On the ID report the controller is **identified by its record**, not by serial (the driver ID *is* the record's
  number): the serial must equal the record's serial, or — when the record has none — the serial reported at the
  first connection (stored in `ScpConnectionStates.ReportedSerialNumber`, then pinned). Mismatch → not accepted,
  problem row; the connection stays attached but nothing is configured and transactions stay off.
- Accepted → exactly the IP Client path: 1107 → 1105 → 1116 → 302 → apply engine (verify / download / 303).
  **No 318**: with IP Server the host chooses the SCP ID in 1013; the ID stored in the controller is not used.
- Records added, deleted, switched mode, renumbered or readdressed while the Gateway runs are picked up within
  ~10 s: removed → **208** detach → **015** delete SCP → **014** delete channel; added → the start sequence above.
- Every step is a *Provisioning* row in the controller activity log, attributed to the record even while offline.

## 2. Decisions

1. **Start order (spec §5.0 rule 5):** driver start = 11 → 19 → IP Server SCPs (from the DB) → 12 IP Client listener,
   so IP Server numbers are reserved before any controller calls in. If the database cannot be read at start, the
   listener still opens and the 10 s loop connects the IP Server controllers later.
2. **Channel numbers:** in memory per driver run, lowest free from 1, skipping the listener's command 12 channel (44);
   at most `MaxControllers − 1` IP Server controllers (command 11 `nPorts`). Not stored in the database.
3. **Host settings** (since 2026-12-18 saved on the Gateway driver page instead, spec §5.3; timer2 is shared with the listener; was `appsettings.json` → `Aero`): `IpServerChannelType` 4 (TLS if the controller offers it; 260 /
   516 / 772 / 1284 allowed), `IpServerRetryIntervalMilliseconds` 15000 (command 12 `timer2`, SDK 10000–20000).
   1013: `e_max` 3, `poll_delay` 5000, `offline_time` 15000, no password (AES not supported in this step).
4. **1013 address string (SDK §3.3):** IPv4 → `a.b.c.d`, other port → `a.b.c.d.port`; IPv6 → `addr` / `addr.port`;
   host name → `name` / `name:port`.
5. **Collision:** a record number that is the driver ID of a connected IP Client controller is not created (problem
   row) until that controller disconnects — the driver has one ID space.
6. **Serial pin is Gateway-written** (`ScpConnectionStates`, not `Scps`), so the Gateway never edits a user's row.

## 3. Changes by layer

| Layer | Change |
|---|---|
| Domain | none (`Scp` already validates IP / host + port for IP Server) |
| Application | `IpServerTargetDto`; `IScpProvisioningService.ListIpServerTargetsAsync`, `IdentifyIpServerAsync`; `IdentifyOutcome.SerialMismatch`; `RecordConnectedAsync` stores the reported serial; `ScpConnectionDto.ReportedSerialNumber` |
| Infrastructure | `ScpConnectionStates.ReportedSerialNumber` (migration `AddReportedSerialNumber`); repository queries |
| Infrastructure.Aero | `AeroCommand` 14 / 15 / 1013 / 207 / 208; `IpServerConnections` (channel numbering, connect / disconnect sequences, address string); `AeroDriver.Start` split into `Start` (11, 19) and `OpenIpClientListener` (12); options + validation |
| Gateway | `IpServerConnectionService` (start-time connect + 10 s reconcile); `DriverLifetimeService` start order; `ControllerProvisioningService` IP Server branch; `ActivityRecorder` keeps IP Server attribution across sessions |
| Web | controller page: reported serial for IP Server, no "reports SCP ID" note for IP Server; mode hint text |

## 3a. Connect from Available controllers (2026-12-15)

IP Server controllers are no longer typed in on the Controllers page. *Connect IP Server controller* (Gateway driver
page → Available controllers) adds a `PendingScps` row; `IpServerConnectionService` connects it identity-only, and
`ControllerProvisioningService` stores the ID report and disconnects. The controller record is then created from the
row and connected as in §1. Details: spec §3.7 rule 4, §5.0, §5.4.

## 4. Bench checks (open item 17 extended)

0. Connect from Available controllers: serial, model, firmware and stored SCP ID appear; the controller is released.

1. Factory X1100 (IP Server, 192.168.0.251): record with that IP → Gateway start → 12 / 1013 / 207 accepted, comm
   status online, ID report, accepted, apply run *In sync*, transactions after 303.
2. Pre-connect 1116 / 1107 / 1105 while the controller is offline: what the driver answers (command status failure,
   nothing, or queued and sent on connect) — recorded, not relied on.
3. Unplug → offline row; replug → reconnects by itself (driver redial), new session, UpToDate.
4. Change the record's IP while running → 208 / 015 / 014 then the new 12 / 1013 / 207; delete the record → detached.
5. After 015, can an IP Client controller get that number again without a driver restart?
6. One IP Client and one IP Server X1100 at the same time (open item 17).
7. Serial mismatch: point a record at another controller → not accepted, problem row.
