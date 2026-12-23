# AccessControll_poc — Project Specification

> **Status:** Draft v0.3 · 2026-11-22 (2026-12-17: the VL70LF and face recognition are out of this phase, details moved to [parked/VL70LF.md](parked/VL70LF.md) — §1.3, §2, §3, §7, §10, §11, §12; both OSDP and Wiegand required — §7.1; 2026-12-16: AAMS requirement document becomes a base reference; access model of reader groups, schedules, access levels and access groups replaces "access rules"; 5,000 levels per controller — §1.1, §1.3, §3.4, §3.6, §3.8, §4, §6.3, §7.5, §7.6, §9, §12, §13; 2026-12-15: location structure, access points between two places, access rules — §3.8 new, §3.4, §3.6, §4, §7.5, §7.6, §9, §12; 2026-12-08: VL70LF identified as the HID Amico face-recognition reader; face enrolment added as step 12 — §1.3, §2, §3.2, §3.5, §3.6, §7.7, §10, §11, §12; 2026-11-29: driver settings shown in the Web, §5.3; 2026-11-30: hardware review against the SDK — clearing removed objects §3.7 rule 3a, 308 after 115 §6.1, OSDP Secure Channel linking §7.1, reader terminal rules §7.1, door inputs never monitored §6.4, first outbox command §3.3) — v0.2 adds SDK terminology, .NET 10 compatibility results (§2.1–2.2) and the solution structure (§3); v0.3 adds hardware configuration via MVC with desired state + publish (§3.7) and the revised build order (§3.6); v0.4 = review against HID SDK spec §3.3, 3.6, 5.3, 5.9–5.15, 11.8, 14.4, 14.7–14.11 (verify-then-reload via RMS, reset rule, IP Client ID assignment, 1116-before-302, IP Client cType values, nTransactions ≥ 60000)
> **Scope:** Proof of concept — use the HID Aero SDK to **establish** a connection with, **configure**, and **communicate** with an HID Aero **X1100** controller driving **HID Signo** card readers over OSDP or Wiegand (§2, §7.1).
> This document is the binding reference for all work in this repository. When code and this spec disagree, fix one of them explicitly — never silently.

---

## 1. Context and goals

### 1.1 Business context

This POC is the hardware-integration foundation for the **VMS & ACS** programme (Attendance, Access Control and Visitor Management) — SANS (client) / NERA (integrator). Agreed in the 12-Nov-2026 workshop (`HID Doc/Extracted/MoM_Access_Visitor_Workshop_2026-11-12.docx`):

- HID hardware is **retained**; NERA builds the integration **via the SDK** (replacing manual work in Access360 / IDCube).
- Rollout starts at one SANS site, then remaining SANS sites, then SACA and NERA → many controllers at remote sites talking to one central host.
- SANS supplies in/out readers, one controller and sample cards for the initial integration test.

**Base requirement reference (2026-12-16, user):** `HID Doc/Extracted/AAMS_Development_Requirement_Specification_Phase1.docx`, an almost final draft. It describes the whole product (access, attendance, visitors, integrations); being listed here does not move its features into the POC scope (§1.3). So far only its access levels and permissions have been checked against our design (§3.8).

Requirements from the workshops that this POC must prove are technically achievable:

| Requirement (MoM) | SDK mechanism | Section |
|---|---|---|
| Automatic card provisioning / revocation (no manual enrolment) | Command 8304 add/update, 3305 delete | §7.6 |
| Card suspension during leave, activation on handover | 8304 `flags` (active bit), activation/deactivation dates | §7.6 |
| Access levels by job family / location; overcome IDCube's 8-groups-per-card limit | 1105 `nAlvl` (up to 32 per card configured here), 2116 | §6.3, §7.5 |
| Door-held-open alert (5–10 min) | 115 `dc_held`, transaction 9:x | §7.3, §8 |
| Detect readers "online but not reading" | 407 ACR status, OSDP reader online/offline CoS, 404 SIO status | §8.3 |
| ~50,000 offline events buffered on controller | 1107 `nTransactions`, 303 transaction index | §6.3, §8.1 |
| Logs not lost when a reader is replaced | Host persists every transaction; logs are keyed by host IDs, not hardware | §9 |
| Attendance feed from in/out readers | Transactions 5:x / 6:x from IN and OUT ACRs | §8.2 |
| Central, hierarchical multi-site view | IP Client mode, one listening channel for all controllers | §5 |

### 1.2 POC goals (definition of done)

1. Host application connects to the X1100 and receives Comm Status + ID Report.
2. Host fully configures the controller from scratch (system, SCP, cardholder DB, time, SIO, I/O, card readers, ACR, formats, schedules, access levels).
3. A card presented to a reader produces a **granted** transaction for an enrolled card and a **denied** transaction for an unknown card, both received by the host. **Changed 2026-12-18:** the Gateway writes them to its log only; storing transactions in the database (and the Card reads / Activity pages) was removed and comes back with step 9 (Access events).
4. Host can remotely unlock the door (311), drive the reader LED/buzzer, and read live status (401/404/407).
5. Host survives controller reboot and network loss: reconnects, re-sends required allocation commands, and collects buffered transactions without loss or duplication.

### 1.3 Out of scope (for this POC)

Visitor management, attendance rules, ERP/Fusion/TeamSmart/Yaqeen/Elm integrations, IDCube migration, mobile credentials, bench testing of SIO expansion boards (X100/X200/X300 — they can be configured in the MVC since step 3a and are compiled like the internal SIO, but no board is on the bench; 2026-12-06), anti-passback (required by the AAMS document, so a later stage with its own design; §12 item 33), elevator control, OSDP file transfer (reader firmware update).

**The VL70LF reader and face recognition are out of this phase** (user, 2026-12-17; they were in scope from 2026-12-08). Nothing in the active work depends on them. What is known, the design and the open questions are kept in [parked/VL70LF.md](parked/VL70LF.md).

---

## 2. Hardware and software baseline

| Item | Value | Notes |
|---|---|---|
| Controller (SCP) | HID Aero **X1100** (X1100A / X1100C) | Internal SIO: 2 reader ports, 7 inputs, 4 outputs (SIO model **196**). Max per SCP: 64 readers/doors, 615 inputs, 388 outputs. |
| Reader | **HID Signo 20, 40, 20K, 40K, 40T** (user, 2026-12-17) | On sale at HID, with OSDP and Wiegand. 20K and 40K have a keypad, 40T a mechanical one; the software sets *has a keypad* from the model (`Reader.KeypadOf`). The connection is chosen per reader (§7.1). Readers saved earlier as plain *Signo* keep that until someone chooses the exact model. The VL70LF is parked (§1.3). |
| Driver (native) | `HIDAeroNet64.dll` | **In use: 4.7.1.41** (`lib/HIDAero/4.7.1.41/`). Target: 4.8.1.3 from `HID Doc/Extracted/Driver/Driver/HID_aero_4_8_1_3.zip` — every file in it is password-protected (§12). |
| .NET wrapper | `HIDAeroWrap64.dll` | **In use: 4.7.1.32**, targets **netstandard 2.0**. Namespace `HID.Aero.ScpdNet.Wrapper`. Driver and wrapper ship together as one SDK package, named after the driver version (here **4.7.1.41**; build setting `AeroSdkVersion`). Since 2026-12-08 the Gateway reports the package, both file versions and the loaded paths at every driver start (`GatewayDriverStates.Sdk*`, migration `AddDriverSdkVersions`); the Gateway driver page shows them under "Configuration", with a warning when the running driver differs from the package. |
| Host OS / arch | **Windows x64 only** | Driver is a native Windows DLL. Every project that loads it must target `x64`, and the DLLs must sit next to the executable (Copy to Output Directory). |
| Host framework | .NET 10, ASP.NET Core | Per `.claude/skills/code-style`. |
| Controller config UI | X1100 Configuration Manager (web) | Default `admin` / `password` after toggling DIP 1. **Must be changed** on first use. |

### 2.1 SDK terminology

"HID Aero SDK" = the whole kit: native driver, .NET wrapper, C/C++ headers (`.h/.lib/.def`), SDK Specification, Getting Started guides, samples and tools. Only two files ship with our application:

```
our C# code → HIDAeroWrap64.dll (.NET API we program against) → HIDAeroNet64.dll (native driver: TCP/TLS, protocol, queues) → network → X1100
```

- Reference **only the wrapper** from .NET; copy the native driver to the output folder.
- Always deploy **both DLLs from the same SDK package** — never mix versions.
- "SDK 4.7 / 4.8" is the version of the kit/driver on the host. The X1100 has its **own firmware version** (reported in the ID report) — versioned independently.
- DLL layout: `lib/HIDAero/<sdk-version>/HIDAeroNet64.dll` + `HIDAeroWrap64.dll`. Switching versions = dropping in a new folder and changing one MSBuild property (`AeroSdkVersion`).

### 2.2 .NET 10 compatibility — results (2026-11-22)

Probe: `tools/AeroSdkCompat` (console, net10.0, x64). Run: `dotnet run [-- --listen [--accept] [--seconds N]] [-p:AeroSdkVersion=x]`; the message pump runs until Q / Esc / Ctrl+C.

| Check | 4.7.1.41 / wrap 4.7.1.32 | 4.8.1.3 |
|---|---|---|
| Wrapper loads in .NET 10 (netstandard 2.0) | ✅ | ⏳ password |
| Native driver loads in x64 process | ✅ | ⏳ |
| P/Invoke `scpGetDllVersion` | ✅ 4.7.1.41 | ⏳ |
| Structure command `scpCfgCmndEx` (cmd 11, `CC_SYS`) | ✅ | ⏳ |
| String command `scpConfigCommand` (cmd 12, IP Client listener 3001) | ✅ | ⏳ |
| Message pump `SCPReplyMessage.GetMessage` (no traffic) | ✅ | ⏳ |
| Shutdown (cmd 203) | ✅ | ⏳ |
| Real controller: CommStatus / ID report / transactions decode | ⏳ hardware | ⏳ |

**Decision:** build on **.NET 10 + SDK 4.x**. Start with 4.7.1.41; move to 4.8.1.3 once the probe passes with it. Real-controller decoding is verified at bench step 1–3 (§11).

Physical prerequisites before any SDK work (from X1100 install guide PLT-04233 / PLT-08293 and Getting Started ch. 04):

- Battery jumper **ON**.
- All DIP switches **OFF** (normal operating mode) — in factory-default mode configuration is **not** saved to flash.
- **Auto-Save ON** in Configuration Manager.
- OSDP reader wiring: two twisted pairs (power + RS-485 A/B), shielded; terminate RS-485 for runs > 200 ft. Wiegand cable may not meet OSDP requirements.

---

## 3. Solution structure

Follows `.claude/skills/code-style` (Clean Architecture, feature folders, `Result` flow, EF Core + SQL Server, **no test project**), with **one deliberate extension: a Windows worker host that owns the HID driver** (§3.1).

### 3.1 Why a separate gateway host

| Constraint | Consequence |
|---|---|
| Driver is a native **Windows x64** DLL | Only one process needs to be Windows-bound; the Web host stays portable. |
| **One driver instance per process**, one listener on TCP 3001 | Hosting it inside the Web app breaks when the web app scales out, recycles (IIS) or restarts during deploys — controllers would drop. |
| Message loop must run **continuously** | A long-running Windows Service is the natural home. |
| Hardware commands must survive restarts and be auditable | Web ↔ gateway talk through **SQL tables** (command outbox + events), not in-memory calls. No extra broker for the POC. |

### 3.2 Projects

Solution name `AccessControl` (placeholder). The solution lives in **`AccessControll_App_poc/`**; repository-level docs, standards, HID material and the probe stay at the root.

```
AccessControll_poc/                  repository root
  docs/PROJECT_SPEC.md   CLAUDE.md   dotnet10-engineering-standards/   HID Doc/
  tools/AeroSdkCompat/               compatibility probe (§2.2) — uses AccessControll_App_poc/lib/HIDAero
  AccessControll_App_poc/            ← the application
    AccessControl.slnx
    global.json                      sdk 10.0.404, rollForward latestPatch
    Directory.Build.props            net10.0, Nullable, ImplicitUsings, analyzers, AeroSdkVersion/AeroSdkDir
    Directory.Packages.props         central package management (all versions pinned here)
    dotnet-tools.json                local dotnet-ef
    lib/HIDAero/<sdk-version>/       HIDAeroNet64.dll + HIDAeroWrap64.dll (§2.1)
    src/
  AccessControl.Domain/              no dependencies
  AccessControl.Application/         -> Domain
  AccessControl.Infrastructure/      -> Application, Domain      EF Core, SQL Server, auditing (portable, AnyCPU)
  AccessControl.Infrastructure.Aero/ -> Application, Domain      ONLY project that references HIDAeroWrap64 (x64)
  AccessControl.Web/                 -> Application, Infrastructure                 MVC admin + monitoring UI
  AccessControl.Gateway/             -> Application, Infrastructure, Infrastructure.Aero
                                        Worker Service, x64, runs as Windows Service
```

Dependency rules (in addition to code-style §1):
- `Web` **must not** reference `Infrastructure.Aero` → it never loads the driver and can run anywhere.
- `Application` defines hardware ports; it never sees Aero types, command numbers or `CC_*` structures.
- `Api` host is **not** built for the POC; add it later for ERP / IDM / visitor integrations (code-style Api rules apply).

### 3.3 Runtime flow

```
 Web (MVC)                         SQL Server                         Gateway (Windows Service, x64)
 ─────────                         ──────────                         ──────────────────────────────
 admin edits card / door  ──►  domain tables (Credentials, …)
                          ──►  ControllerCommands (outbox) ──poll──►  CommandDispatcher
                                  Pending→Sent→Succeeded/Failed ◄───  translates to Aero cmds → driver
                                                                      AeroMessagePump (GetMessage loop)
 live monitoring  ◄──poll──    AccessEvents (append-only)    ◄──────  TransactionMapper
                               Controllers.Status / LastSeen ◄──────  CommStatus / ID report handler
                               ControllerSyncState           ◄──────  ProvisioningService (reconnect → 1107/1105 → full or delta download)
```

- Web writes **intent** ("upsert credential X", "unlock door Y") as `ControllerCommand` rows; the gateway translates intent into SDK commands. The outbox speaks domain language, not Aero.
- Every reply is persisted before processing (§3.5 rule 4 — suspended since 2026-12-18, see there). Duplicate transactions are to be ignored via a unique key `(ScpId, TransactionSerial, OccurredAtUtc)`: the time is part of the key because serials restart after a 301 reset.
- Desired state lives in the database; on (re)connect the gateway re-provisions the controller from it.

### 3.4 Folders per project

```
AccessControl.Domain/
  Common/Entities/                 BaseEntity, AuditableEntity, IHasDisplayName        (shared kernel)
  Common/Results/                  Result, Result<T>
  Entities/                        Organization, Location (site, building, area, room), SecurityLevel (§3.8), Controller, Door (+ Reader child), CardFormat, Schedule (+ ScheduleInterval),
                                   Holiday, ReaderGroup, AccessLevel, AccessGroup (§3.8), Cardholder, Credential,
                                   AccessEvent, ControllerCommand
  Enums/{Feature}/                 ControllerStatus, ConnectionMode, ReaderInterface (Osdp/Wiegand), DoorMode,
                                   CredentialStatus, CommandStatus, CommandKind, AccessEventKind …

AccessControl.Application/
  Common/Interfaces/               ICurrentUser
  Common/Paging/                   PagedRequest, PagedResponse<T>
  Features/{Feature}/              Service, Errors, DTOs/, Interfaces/, Ports/   (code-style slice)
  Features/ControllerCommands/     outbox (2026-11-30, first kind: OSDP reader linking): ControllerCommandService (Web: queue
                                   intent, list recent), ControllerCommandDispatchService (Gateway: Pending → Sent → Succeeded /
                                   Failed), Ports/IControllerCommandRepository; later features add kinds (unlock, mode, LED).
                                   Kinds 3 / 4 (simulated card read, 2026-12-05) were removed 2026-12-18 — not reused
  Hardware/Ports/                  IControllerDriver   — implemented by Infrastructure.Aero; added in step 4, when Application's
                                   provisioning first needs the driver (step 1 keeps all driver logic inside Infrastructure.Aero)
  DependencyInjection.cs           AddApplication()

AccessControl.Infrastructure/
  Auditing/                        AuditableEntityInterceptor, CurrentUser
  Persistence/AccessControlDbContext.cs
  Persistence/Features/{Feature}/  Configuration, Repository, Queries
  Persistence/Migrations/
  DependencyInjection.cs           AddInfrastructure(configuration)

AccessControl.Infrastructure.Aero/         <PlatformTarget>x64</PlatformTarget>, references lib/HIDAero/$(AeroSdkVersion)
  AeroOptions.cs                   section "Aero": ChannelId, Port, ChannelType, TimeoutMs, DebugFile, GmtOffset …
  Driver/AeroDriverHost.cs         singleton: cmd 11 + cmd 12 on start, cmd 203 on stop
  Driver/AeroCommandWriter.cs      scpCfgCmndEx (structure-based); command tags; maps CmndStatus/NAK back to callers
  Driver/AeroControllerDriver.cs   implements IControllerDriver
  Messages/AeroMessagePump.cs      dedicated thread: GetMessage loop → Channel<AeroReply>
  Messages/Mappers/                CommStatus, IdReport, Transaction, CmndStatus, Nak, Sr* → Application DTOs
  Commands/                        one builder per command family: Scp (1107/1105/1116/302/303), Sio (108/109/110/111),
                                   Reader (112), Acr (115), Points (113/114), Formats (1102), Schedules (1104/3103),
                                   AccessLevels (2116), Cards (8304/3305), Control (307/308/311/315/325)
  Descriptions/                    code → text tables (comm status, error codes, transaction types)
  DependencyInjection.cs           AddAeroDriver(configuration)

AccessControl.Gateway/                     Worker Service, <PlatformTarget>x64</PlatformTarget>, UseWindowsService()
  Program.cs                       AddApplication + AddInfrastructure + AddAeroDriver + hosted services
  Services/DriverLifetimeService.cs        start/stop driver
  Services/ReplyProcessingService.cs       consumes Channel<AeroReply> → persist events/status
  Services/CommandDispatchService.cs       polls the ControllerCommands outbox every 2 s, posts to online controllers (session
                                           driver ID), completes from CmndStatus; fails on timeout, connection loss, restart,
                                           or when not sent within 5 min (ControllerCommand.PendingLifetime)
  Services/ProvisioningService.cs          on ID report: accept (1107 within 15 s), 1105, time, sync config, 303
  Services/DriverStateReportingService.cs  reports the driver's start values (11/19/12) + 30 s heartbeat → GatewayDriverStates
  appsettings.json                  Aero section (debug file, command timeout; not the 11/19/12 values, §5.3); connection string via user-secrets / env

AccessControl.Web/
  Features/{Feature}/              Controller, Models/, Views/   (code-style MVC slice, modal forms, live refresh)
```

**Naming (decided 2026-11-23):** the HID controller is called **`Scp`** in code — entity `Scp`, feature folder `Scps`, MVC `ScpsController`, route `/Scps`, related types `SioPanel`, `ScpConfigVersion`, `PendingScp`, `ScpSyncStatus`. It matches the SDK vocabulary (`nSCPId`, SCP number) and avoids clashing with MVC's `Controller`. **UI labels say "Controller"** ("New controller", "Controller: Main gate"). Where this spec says *Controller* / *Controllers* for the entity or table, read `Scp` / `Scps`.

**Naming (decided 2026-11-30): "Access point" in the UI, `Door` in code.** What the controller models as an ACR (command 115) is labelled **access point** everywhere in the Web (the SDK's own term in `ap_status`, 9:x); the entity, table and code stay `Door` / `Doors`. Each access point has a display-only **Type** — Door, Gate, Turnstile, Barrier (`Doors.Type`, migration `AddAccessPointType`, existing rows = Door). Today the type changes wording and drawings only: it is not in the published snapshot and changes no command. **Corrected 2026-12-15:** HID does have a setting for turnstiles (115 `access_cfg` 3, SDK §8.2). When turnstile support is built (§3.8 rule 8), the type becomes part of the snapshot. *Barrier* stays in the code but vehicle barriers are out of scope. The sensor keeps its standard name **door contact** (SDK door status monitor).

### 3.5 Rules

1. **Single owner of the driver.** Exactly one `AeroDriverHost` per process. The driver is thread-safe, but initialization (cmd 11), channel creation and shutdown happen once.
2. **Structure-based commands in production code** (`SCPConfig.scpCfgCmndEx(enCfgCmnd, CC_xxx)`). String commands (`SCPDLL.scpConfigCommand`) are allowed for diagnostics/console only. Structure-based is faster and type-checked.
3. **Continuous message loop.** The host must call `SCPReplyMessage.GetMessage()` continuously (20 ms idle delay, our choice: HID only asks for frequent calls) or the connection is not maintained. The pump never blocks on business logic — it hands replies to an in-process channel; consumers persist/dispatch.
4. **Every reply is persisted before it is processed** (transactions especially) — this is what makes logs survive reader replacement and host restarts. **Suspended 2026-12-18:** the activity log (`ControllerTransactions`, `DriverMessages`) and `CardReads` were removed; until step 9 brings storage back, replies are only written to the Gateway log (card reads with their bits / format / facility / card number).
5. **Command result tracking.** Each posted command gets a tag; correlate `SCPReplyCmndStatus` (OK / NAK) back to the caller. A configuration step is only "done" when its command status is OK.
6. **Hardware IDs are configuration, not identity.** SCP number, ACR number, card-format number, access-level number etc. are allocated by the host and stored against domain entities; domain logic never hard-codes them.
7. **Time.** Controller timestamps are **UTC epoch seconds**. Store as `DateTimeOffset …AtUtc`; convert for display only. Use `TimeProvider` in host code.
8. Native-DLL failures (DllNotFound, BadImageFormat) must fail fast at startup with a clear message (x86/x64 mismatch is the usual cause).
9. Only `AccessControl.Infrastructure.Aero` references the wrapper; only `AccessControl.Gateway` loads it. Exactly one Gateway instance per controller estate (it owns TCP 3001).

### 3.6 Build order

Each step is finished across all layers and builds cleanly before the next (code-style new-system §7). Verification = `dotnet build` + manual checks; no test project.

| # | Step | Delivers | Spec |
|---|---|---|---|
| 0 | Scaffold solution + shared kernel ✅ (2026-11-22). First migration deferred to step 2 — with no entities it would be empty | empty Web + Gateway running | code-style |
| 1 | **Gateway skeleton** ✅ code (2026-11-22), bench pending: driver lifetime (11/12/203), message pump, command writer (tag → CmndStatus/NAK), reply mappers, IP Client listener, acceptance 1107 → 1105 → 1116 → 302 → 303; replies **logged** (tables arrive in step 2). The temporary `Aero:AutoAcceptControllers` flag was **removed in step 4a** (2026-11-25): controllers are now accepted only when their serial is on a controller record. 203 is the only string command (no wrapper enum entry). | X1100 connects; ID report + comm status in the log | §5 |
| 2 | **Sites & Controllers** ✅ (2026-11-23) in MVC (`Sites`, `Scps` → UI "Controllers"): CRUD, model catalog (`Domain/Catalog/HardwareCatalog`), internal SIO 0 auto-created, connection mode (IP Client: serial required, no IP; IP Server: IP + port 3001), allocation stored per controller (`ScpAllocation`: GMT offset editable at creation only; events / cards / levels display-only at §6.3 defaults until card-size limits are validated), soft delete, a site with controllers cannot be deleted; migration `AddSitesAndScps` applied | controller registry (desired state, not yet applied) | §3.7, §4 |
| 3 | **SIO panels, inputs/outputs, readers, doors** ✅ (2026-11-23) in MVC — saved only. 3a: external X100/X200/X300 on RS-485, all points from the catalog, input contact / supervision / monitoring, relay pulse (migrations `AddSioPoints`, `DedicatedInputsNotMonitored`). 3b: readers (OSDP address 0-3 / baud / secure channel, or Wiegand + keypad) and doors (entry + optional exit reader, lock relay, door contact, exit button, lock times, held-open, access mode; one door per reader / relay / input) (migration `AddReadersAndDoors`). Plan: `docs/plans/step-3-sio-points-readers-doors.md` | full hardware configuration per controller in the DB | §3.7, §6.4, §7.1–7.3 |
| 4 | **Publish + provisioning engine**: publish versions, match/adopt controllers, build & apply the command list, record OK/NAK, `AppliedVersion`, re-apply on reconnect; live status page. Plan: `docs/plans/step-4-publish-and-provisioning.md`. **4b-1 ✅ (2026-11-24)**: Publish → immutable `ScpConfigVersions` snapshot, unpublished-changes detection, derived sync status, Commands page (filled by the Gateway from 4b-2), paired exit ACRs (`Doors.ExitAcrNumber`); migration `AddPublishAndProvisioning` applied. **4b-2 ✅ (2026-11-25)**: `ScpConfigurationCompiler` (Infrastructure.Aero) turns each published snapshot into 108 → 109 off → 110 … 115 → 109 on; the Gateway's `ConfigurationCompileService` stores the list + command hash within ~5 s; HID string form is read from the posted structure. **4a ✅ code (2026-11-25), bench pending**: **Available controllers** page (`PendingScps`: unknown IP Client controllers that called in; Create controller from one / Link to existing / Reject / Restore; "linked" derived from a record carrying the serial); Gateway `ControllerProvisioningService` replaces auto-accept (unknown → listed, not accepted; known → 1107 / 1105 / 1116 / 302 with the record's allocation → 318 when the stored ID differs → 303); command **19** at driver start (range 10000–10999), `Scp.MaxScpNumber` 9999; serial locked once matched; `ScpConnectionStates` online / offline; migration `AddPendingScps` applied. **4c apply engine ✅ code (2026-12-03), bench pending**: Gateway `ConfigurationApplyService` + Aero `ConfigurationApplier` — after acceptance, one run per session for the latest compiled version: **1853** (SIO / MP / CP / ACR allocations; fewer than 1107 allocates → Failed "re-initialize required") → **1851** config marker (equal → UpToDate) → configuration commands one at a time, each awaiting its CmndStatus (first non-OK → Failed with the NAK) → **1852** allocate + write marker → **211** `4` / `5` → **303** once per session in every outcome; a version published while online is applied within ~5 s; lost connection → Interrupted; runs and every command result in `ScpApplyRuns` / `ScpApplyResults`, `AppliedVersion` / `ApplyState` in `ScpConnectionStates`; structures are recompiled from the snapshots and must equal the stored command hash (else Failed "publish again"); no migration | the X1100 is configured from the DB | §3.7, §5, §6 |
| 4c-UX | **Hardware workspace** ✅ code (2026-11-30), bench pending: `/Scps/{id}/Hardware` with views System map · I/O boards · Readers · Doors · Enclosure & power · Inputs & relays · Review & publish · Live status; board / reader / DIP / door-plan drawings generated from `HardwareCatalog` (terminal labels and facts from the install guides, each with its source); point roles derived with the compiler's 113/114/115 rules (`PointRoles`); draft-vs-published diff; non-blocking checks; bulk enclosure monitoring; policy `HardwareConfiguration` on `ScpsController` (allows all until sign-in exists). **Live status:** the Gateway's `HardwareStatusService` sends **404** (SIO: `com_status`, `ct_stat`, `pw_stat`, `ip_stat` / `op_stat` / `rdr_stat`) and **407** (ACR: mode, `door_status`, `ap_status`, `strk_status`) every 30 s to accepted online controllers and after 2:x / 7:x / 9:x transactions → `ScpHardwareStates` (Gateway-written; migration `AddHardwareStatus` applied). Codes read per SDK TypeSioComm / TypeCoS / reader-tamper / TypeCoSDoor tables. Details page now links to the workspace. Note: external boards accept DIP addresses 0-31 (install guides); **2026-12-02:** `SioPanel.MaxRs485Address` raised to 31, 16 boards per port (SDK §6.2 / §6.3; see §6.4). Plan: `docs/plans/step-4c-hardware-workspace-ux.md` | hardware built, reviewed and monitored in one place | §3.7, §8.3 |
| 4c-fix | **Hardware review against the SDK** ✅ code (2026-11-30), bench pending: compiler clears objects removed since any earlier version (§3.7 rule 3a) and ends the download with 308 per ACR (§6.1); Secure Channel adds "no discover" and the Readers view queues **Link reader** (308 mode 29 / 30) through the new `ControllerCommands` outbox + Gateway `CommandDispatchService` (§7.1); reader terminal rules and OSDP keypad flag (§7.1); door inputs never monitored (§6.4). Migration `AddControllerCommands` applied (recompiles all versions). | removals reach the controller; mode changes take effect; Secure Channel readers can be paired | §3.7, §6, §7.1 |
| 4e | **IP Server connections** ✅ code (2026-12-14), bench pending: the Gateway connects to IP Server records (12 / 1013 / pre-connect 1116 / 1107 / 1105 / 207 at start, before the IP Client listener; 10 s re-sync with 208 / 015 / 014 on delete or change), identifies the answering controller by record + serial (first serial pinned when the record has none; migration `AddReportedSerialNumber`), then the same acceptance and apply engine as IP Client. For taking over controllers installed as IP Server. Plan: `docs/plans/step-4e-ip-server-connections.md` | both connection modes in one Gateway | §5.0, §5.4 |
| 5 | **Card formats** (+ raw 3:1 capture view to discover a card's format) — **5-thin ✅ code (2026-12-03), bench pending** (the 4c apply engine now sends published versions): system-wide `CardFormats` (number 0–7, HID presets H10301 / H10304 / H10302 or custom layout) in every controller's snapshot → compiler sends 1102 after 308 and sets every ACR's `cd_format` bitmap; removed numbers → 1102 function_id 0. The Card reads part (Gateway `CardReadRecorder` → `CardReads`, Web **Card reads** page with raw-bit decoding and *Simulate a card read*) was **removed 2026-12-18** (migration `RemoveCardReadsActivityAndSimulation`); card reads are in the Gateway log only. Plan: `docs/plans/step-5-8-card-thin-slice.md` | 1102 | §7.4 |
| L1 | **Locations** ✅ (2026-12-16; features `Organizations`, `Cities`, `Locations`, `SecurityLevels` → UI menu "Organizations"; migrations `AddLocationStructure`, `AddCities`) | Organizations, place tree (site, building, area, room), city list, security levels; the existing site moves in and keeps its ID; controllers get *installed in* | §3.8 |
| L2 | **Access points between places** — **L2a ✅ (2026-12-16)**: locations, purpose, exit reader meaning, attendance, generated names, *installed in* for boards (migration `AddAccessPointLocations`). **L2b next**: emergency exit without reader, strike mode, extended time, reader enabled, 254 s maximum | Leads to / From, meaning of the exit reader, purpose, attendance flag, generated names, emergency exit without reader | §3.8 |
| 6 | **Schedules & Holidays** (stage L3) | 1104 / 3103, including Ramadan hours | §7.5 |
| 7 | **Reader groups and access levels** (stage L3) | created by administrators, with change history and their own permission → 2116 per controller; 1107 `nAlvl` 5,000; route check, preview | §3.8, §6.3, §7.5 |
| 8 | **Cardholders & Credentials** (stage L4) | 8304 / 3305 / 1220, suspend / activate / replace, access groups, assignments (validity, how granted), 124 for dated levels, 32-level check, exceptions, area owners, pending state per controller | §3.8, §7.6 |
| 9 | **Access events** (live list, filters) — **9a part 1 removed 2026-12-18** (tables, Gateway recorder and writer, `/ControllerActivity` page, *Latest driver messages*, workspace links; migration `RemoveCardReadsActivityAndSimulation`); storing transactions starts again here. What it was: controller activity log (`docs/plans/step-9a-part1-controller-activity-log.md`): every transaction in `ControllerTransactions` (type, code, serial, source, the type's fields as JSON; unique per controller + serial + time) and every other driver reply plus the Gateway's own notes in `DriverMessages` (connection, ID report, acceptance, command status / NAK / unanswered, transaction log status, serial gap, status replies, driver start / stop); written by one batched background writer in the Gateway (reply loop never waits for SQL); `/ControllerActivity` page (two tabs, filters, live page 1), *Latest driver messages* on the Gateway driver page, links from the workspace Live status; driver debug file in Development. Part 2 (classification, alarms, Events page): `docs/plans/step-9a-events-and-alarms.md` | granted/denied, door alarms | §8.2 |
| 10 | **Door commands** (unlock, mode, LED) | 311 / 308 / 315 via outbox | §8.4 |
| 11 | Bench checklist | POC sign-off | §11 |
| 12 | **Face enrolment** — **parked 2026-12-17**, not in this phase | — | [parked/VL70LF.md](parked/VL70LF.md) |

Steps 2–10 each touch Web + Application + Infrastructure; steps 1, 4–8, 10 also add command builders in Infrastructure.Aero. Steps 5–7 use the same publish pattern as step 4.

### 3.7 Hardware configuration: desired state and publish

SCPs, SIOs, I/O points, readers and doors are **entered by users in the MVC**, saved in the database as the **desired configuration**, and applied to the hardware **by the Gateway** through the SDK. The Web never sends SDK commands.

**Why desired state (not one SDK command per click):** the controller may be offline when the user saves; the SDK requires 1107/1105 to be re-sent after every reconnect (§5.4); half-finished edits must not reach the hardware; the DB must answer "what is on the controller"; a replaced controller must be re-configurable without re-entry.

**Flow (example: first X1100 "Main gate", SCP 1):**

```
MVC (user)                                  DB                                    Gateway (SDK)
1. Site "HQ"                            ─►  Site
2. Controller "Main gate", SCP 1,       ─►  Controller (ScpNumber 1, X1100, IpClient,
   X1100, IP Client (serial left empty)      Serial null, Status NotPublished)
                                             + SIO 0 (internal, model 196) auto-created
3. Name I/O, add the reader, door 1     ─►  SIO / Inputs / Outputs / Readers / Doors
4. "Publish configuration"              ─►  ConfigVersion 1 (who, when) → Pending
                                                                          ◄─ X1100 connects (ID report, serial 2001843)
                                            PendingScp (serial, model,       unknown serial → not accepted
                                            firmware, MAC)
4b. Pending controllers: adopt 2001843  ─►  "Main gate".Serial = 2001843 (from the ID report)
    into "Main gate"                                                      ◄─ next connection: match → "Main gate"
                                                                             (318 → SCP ID 2)
                                                                             1107 → 1105 → 1116 → 302 → 108 → 109(off)
                                                                             → 110… → 111… → 112 → 113/114 → 115
                                                                             → 109(on) → 308 per ACR → 303
                                        ◄─  per-command OK/NAK, AppliedVersion 1 → InSync
5. Controller page: Online · In sync (v1) · command log
```

**Rules:**

| # | Rule |
|---|---|
| 1 | **Explicit publish.** Editing changes the draft only; "Publish configuration" creates an immutable `ConfigVersion` (number, published by, at). The Gateway applies only published versions. |
| 2 | **Sync status per controller:** `NotPublished` → `Pending` → `Applying` → `InSync` / `Failed` (with the NAK'd command and reason). `PublishedVersion` vs `AppliedVersion` shown in the UI. The status is **derived, not stored**: `Scps.PublishedVersion` is written by users only; `AppliedVersion` and the apply state live in `ScpConnectionStates`, written by the Gateway only, so Gateway updates never cause concurrency conflicts on a user's edit form. |
| 3 | **Verify, then reload only what is out of sync** (HID SDK §5.13–5.14). On every connect the Gateway sends 1107/1105 (required to accept the connection and to interpret transactions), then reads the **config marker** it stored in the controller's Remote Memory Storage (**1851**) and the structure allocations (**1853**). Marker = applied `ConfigVersion` + hash. Equal to the published version → nothing to download. Different or missing → download the configuration (§6 order), write the new marker (**1852**), save to flash (**211**). Card data later uses its own marker so only changed cardholders are reloaded. **Marker layout** (decided 2026-12-03, SDK §5.14 leaves it to the application): a 64-byte RMS area (`1852 <scp> 64 0 0 0`), written at offset 0 as 40 bytes — `"ACP"` + layout version 1, the version number (int32 little endian), the 32-byte SHA-256 command hash (`1852 <scp> 0 0 40 <hex>`); read back with `1851 <scp> 0 1`. Anything else read back (no area, NAK, other data) = no marker → full download. The marker is written only after every configuration command was answered OK, so a failed or interrupted run keeps the old one. |
| 3a | **Removed objects are cleared, not left behind** (decided 2026-11-30). The controller keeps every object it was given until it is overwritten, and the SDK has no delete for most of them, so a download of only the current objects would leave a removed access point's ACR still reading its reader and driving its relay. Each version is therefore compiled against **every earlier published version of the controller** (it may have missed the ones in between) and clears what they defined and it does not: removed board → **109** `enable` 0; slot that had an OSDP reader and has none now → **112** LED mode 10 (`IDRDR_L_CLR_OSDP`, SDK §6.7) before any new 112; unused monitor / control point → **113 / 114** with SIO −1 ("removes physical link", SDK §7.2–7.3), e.g. a relay that became a door lock loses its control point; unused ACR (removed access point or exit reader) → **115** with every link −1 and default mode 1, then **308** mode 1. Clears are idempotent and part of the version's command hash. |
| 4 | **Controller matching by serial number; the serial comes from the controller's ID report** (IP Client; decided 2026-11-24). The serial is **optional** on a controller record: empty = pre-registered, awaiting adoption; a user may type it to pre-register a known controller, which is then matched automatically on first connection. **Every controller is created from an available controller** (`PendingScps`; decided 2026-12-15, replaces creating a record before the hardware connects): *Add controller* on the Controllers page only selects from that list, and the service takes serial, connection mode, address and model from it. The SCP number is suggested from the controller's stored ID when no record uses it, else the lowest free one from 2 (1 is never used for a record). Records created earlier without a serial stay valid and can still be linked. Adoption writes the serial from the ID report into the record; once a controller has been matched, its serial changes only through an explicit "Replace controller" / re-adopt action (step 4). An unregistered controller that connects appears as **Pending controller** (serial, model, firmware, MAC from the ID report). It is **not** accepted (no 1107), so the driver detaches it after `provisioning_time`; it retries and stays listed until a user adopts it (links to a record) or rejects it. On adoption the Gateway programs the controller's ID with **318** = the record's SCP number, so the driver assigns that ID on later connections (SDK §14.11 default behaviour). New controllers ship with ID **1**, so the first unconfigured controller may arrive as SCP 1. |
| 4a | **Allocation changes need a reset.** Changing 1107 (capacities, GMT offset, number of SIOs/points/readers…) or 1105 (card record layout) requires **301 Reset SCP** first (SDK §5.15), which **erases the controller's database and its unreported transactions**. These fields are therefore set once at creation; changing them is a separate, explicitly confirmed "Re-initialize controller" action that first collects pending transactions, then 301, then a full download. |
| 4b | **Firmware tracking.** The ID report firmware version is stored; a mismatch with the supported version is flagged in the UI (SDK §5.13). |
| 5 | **Connection mode per controller** (IP Client default / IP Server); both modes can run in the same Gateway (§5.0). Only IP Client controllers can be **discovered** (they call in); an IP Server controller must be entered with its IP. IP Server needs the controller IP; the Gateway sends 12 (own channel) + 1013 + 207 itself. Network / host-comm settings themselves are commissioned manually on the controller and are read-only in our software (§5.2.1). |
| 6 | **Model catalog** (Domain): per model the SIO model code and I/O/reader counts — X1100 internal 196: 7 in / 4 out / 2 reader ports (4 reader slots); X100 193: 7/4/2; X100B (version B of the X100, added 2026-12-21): same I/O, also sent as model 193 in command 109, stored as its hardware ID 228 so the board check can tell the two apart; X200 194: 19/2/0; X300 195: 5/12/0. Creating an X1100 auto-creates SIO 0 with its points. |
| 7 | **Domain validation:** unique SCP number; max 16 SIOs per RS-485 port, unique address per port; point/reader numbers within the model's counts; a door references a reader, lock output, contact and exit inputs on the same controller. |
| 8 | **User-facing vs derived:** users enter names, types (door contact, exit button, lock, aux…), NO/NC, ports, addresses, reader interface (OSDP/Wiegand, address, secure channel), door timings. SDK fields (`osdp_flags`, `icvt_num`, 115 field list, capacities) are **derived** in Infrastructure.Aero; capacities default to §6.3 and sit in an Advanced section. |
| 9 | **Operational commands** (unlock, door mode, LED — step 10; OSDP reader linking — 2026-11-30) are not configuration: they go through the `ControllerCommands` outbox immediately and are not versioned. A request not sent within 5 minutes fails instead of running later (an operational action only makes sense while someone is at the hardware). **Exception:** the configuration download ends with **308** per ACR = the door's access mode, because 115 `default_mode` only applies at the controller's next warm start (SDK §8.2 field 33); this 308 is part of the version and its hash. |

**Web access (later):** the MVC will be used only by administrators and authorized technicians, with configuration and publish pages restricted to specific people. The design is deferred; pages are built so a server-side authorization check can be added per controller/action without restructuring.

### 3.8 Locations, access points and access levels

Structure approved by the user on 2026-12-15, access model (rules 7–7e) on 2026-12-16. **Built: rules 1–3 and 6 (stage L1)
and 4–5 (stage L2a), both 2026-12-16.** The meaning of the exit reader is stored; access levels use it from L3. Level and parent of a place are fixed when it is created. A room inside an area may leave its security level
empty and then follows its area. The rest is not built yet.
Cases, examples and the check against the workshop minutes and the AAMS requirement document: `docs/plans/location-structure-and-access-points.md`.

**Naming (2026-12-16, user): the main menu item is "Organizations", with the tabs Organizations, Locations and Security levels; the city list opens from Locations (*Manage cities*).** Lists, forms and paths always follow Organization › City › Site › Building › Area › Room; controllers show their site as `SANS / Jeddah / HQ`. "Place" in these rules means the same: any site, building, area or room.

**Locations:** Organization → (City) → Site → Building → Area → Room. The city groups sites on screen; it is not a level of the tree (rule 1). They exist only in our database; a controller never receives
a place.

| Level | Parent | Fields besides code and name |
|---|---|---|
| Organization (SANS, NERA, SACA) | — | |
| Site | Organization | city (required, from the list), owners |
| Building | Site | owners |
| Area (floor, wing, department, yard) | Building, Site, or another area (one level deep) | security level, owners |
| Room | Area or Building | security level, owners |

A place can have one or more **area owners** (added in L4, because they are people).

| # | Rule |
|---|---|
| 1 | **Levels can be skipped, never reordered.** **City is a list** (`Cities`: code, name) shared by all organizations; every site must choose one (user, 2026-12-16; was free text). It groups and filters sites, shown as Organization › City › Site, and has no owners, doors or access of its own. If SANS needs city or regional managers, the list is extended. A floor is an area. A code and a name are unique inside the parent; codes have no hyphen. A place that is in use cannot be deleted. A door or gate is an access point, never an area. Generated access point names start with the organization code: `SANS-HQ-A-GF-SRV-IN`; a second access point into the same location gets a number, `SANS-HQ-B1-2-IN` (user, 2026-12-16; plan §3.1). |
| 2 | **Storage:** `Organizations`, `Cities`, plus one `Locations` table (level, parent, code, name) for site, building, area and room, so an access point or reader group needs one link to "a place". |
| 3 | **Security levels are data** (`SecurityLevels`: code, name, rank, review period, owner approval). They start as General and Restricted and take the SMS values later. Every new area must be given one, and every room except one inside an area, which may follow its area. |
| 4 | **An access point links two places:** *From* (or Outside) and *Leads to* (required). It is not a child of a room. Its places are in the same site as its controller; buildings may differ. |
| 5 | **Exit reader meaning:** *Leaving* (default) or *Entering the other place*, where the reader needs access to the place it leads into. |
| 6 | **A controller belongs to a site**, with an optional *installed in* place that has no effect on access; an external board has its own (L2a). Its site cannot change while it has access points or boards placed in it. |
| 7 | **Access model — four parts created by administrators** (2026-12-16; replaces "access rule"). **Reader group** = name, site, description and access points. **Schedule** = days, hours, holidays; enabled or disabled. **Access level** = one or more reader groups + one schedule. **Access group** = several access levels, given by job role and site. A single access level can also be given directly to a person. Groups are not nested. Administrators never see HID level numbers. |
| 7a | **Access points of a reader group** = a list of: entrances of a place, a place with everything inside up to a chosen security level, or single access points. Nothing opens by default. Higher security levels are never included silently. The exit reader (*Leaving*) is open at all times to people with the access level. Changes that open doors to more people are previewed. Personal exceptions override access levels and have a reason and an end date. A **security level** describes a place; an **access level** describes who may enter and when. |
| 7b | **Sites and permissions.** A reader group belongs to one site. An access level may combine reader groups of different sites, but only a central administrator can create or change it. These pages have their own permission; sign-in and administrator rights by site are needed before real use. |
| 7c | **History.** Reader groups and access levels record who changed them and when. Each assignment to a person records its validity dates and how it was granted (role, request, temporary). |
| 7d | **At most 32 access levels per card on each controller.** The software refuses the 33rd. |
| 7e | **Temporary access.** Visitors and contractors: the card's own activation / deactivation dates. Employees: a dated level (2116 + 124), shared by everyone with the same access level and period, because each different period uses another level number on the controller. |
| 8 | **Entrance types:** doors, gates, emergency exits without a reader (L2); schedule-unlocked doors (L3); turnstiles once model and wiring are known. **Excluded:** elevators, vehicle barriers, outdoor readers. The access point type *Barrier* is listed but cannot be chosen (2026-12-21). Reader-only points and airlocks: not planned now. |
| 9 | **Card numbers are unique in one installation**, because a controller finds a card by its number alone. SANS and NERA confirmed no duplicates (user, 2026-12-15). SACA may be isolated (§12 item 27). |
| 10 | **Removed access at an offline controller keeps working until it reconnects.** The software shows the change as pending. |

---

## 4. Identifier plan

| Object | Value for POC | Rule |
|---|---|---|
| SCP ID (`nSCPId`) | **2** (or ID reported by controller in IP Client mode) | Host-allocated, unique across the whole estate and across both modes. Stored on `Controller`. Record numbers are **2–9999**: 1 is left for new factory controllers, which mostly call in with stored ID 1 (decided 2026-12-20, `Scp.MinScpNumber`); 10000–10999 is the driver's IP Client fallback range (cmd 19, §5.0). A connected controller is addressed by its session's driver ID. |
| Host channel (IP Client) | **44**, port **3001** | One listening channel for all controllers. |
| Host channel (IP Server) | **257** | One channel per controller, never 44; runs alongside the IP Client listener (§5.0); `nPorts` must equal `nScps` in cmd 11. |
| MSP1 driver 0 | port **3** (internal) | X1100 internal SIO. |
| MSP1 driver 1 / 2 | port **1** / **2** (RS-485) | Reserved for X100/X200/X300 later (16 SIOs each). |
| SIO 0 | X1100 internal, model **196** | 7 inputs, 4 outputs, 2 reader ports (configure 4 reader slots as in guide). |
| Reader 0 / 1 on SIO 0 | Reader **IN** / reader **OUT** | Reader ports 1/2 on the board. |
| ACR numbers | Door number = entry ACR; a door with an exit reader gets a second, **paired** ACR (`Doors.ExitAcrNumber`, lowest free number, stable while the exit reader stays) | SDK §8.1.3 paired readers: entry ACR `access_cfg` 1 controls the door; exit ACR `access_cfg` 2, strike/door/REX −1. Doors + exit ACRs ≤ 64. |
| Card format 0..7 | Defined per actual card bit-layout | Max **8 formats per ACR** (`cd_format` bitmap). |
| Timezone 1 | 24×7 | Timezone 0 is reserved ("none"). |
| Access level 1.. | Host-allocated **per controller** (2026-12-15) | Access level 0 = none. Level 1 on two controllers can mean different things; 5,000 per controller (1107, §6.3), 32 per card per controller (1105). |

---

## 5. Establishing communication

### 5.0 Where our software starts (decided 2026-11-25)

Source: Getting Started ch. 03 *Establishing Connection*, SDK §3.2, §3.3.1, §5.3, §14.11, AeroChat sample.

**Boundary.** Everything up to and including the **X1100 Configuration Manager** (Host Comm: connection type, data
security, host IP for IP Client, port 3001 → Accept → Apply Settings, Reboot) is **manual commissioning** (§5.2.1).
**Our software starts after that reboot**, for either mode:

| | **IP Client** (target) | **IP Server** (lab) |
|---|---|---|
| Who opens the TCP connection | The controller calls the Gateway | The Gateway calls the controller |
| What our software does first | Gateway start: **11** → **19** (ID range, §5.3) → **12** listener (channel 44, cType 7, port 3001) — one channel for all controllers | Gateway start: **11**; then per controller record: **12** (own channel, cType 4) → **1013** (SCP ID + IP) → 1116 / 1107 / 1105 → **207** attach |
| Channel required? | **Yes — before any controller can be detected** | **Yes — before the Gateway can connect**, one per controller |
| Then | Comm Status + ID Report → match by serial → 1107 … (§5.3) | Comm Status + ID Report → serial must equal the record's → 1107 … (§5.4) |

**Discovering available controllers** (the user links a physical SCP to a logical one, then configures it):

| | IP Client | IP Server |
|---|---|---|
| Getting on the **Available controllers** list | **Yes, automatic.** Every commissioned controller calls in and sends its ID report (serial, model, firmware, MAC, programmed SCP ID). An unknown serial is listed under **Available controllers** and **not** accepted; the driver drops it after ~15 s and it keeps calling back, so the list shows *last seen* (§3.7 rule 4). | **No.** The controller only waits; neither the SDK nor HID's tools offer a network scan. Since 2026-12-15 the user enters the IP and port on the **Available controllers** card (*Connect IP Server controller*); only a `PendingScps` row is added. The Gateway connects to read the ID report (§5.4), then disconnects. |
| Linking | *Create controller from this* (serial pre-filled) or *Link to an existing controller* (serial written into the record) → **318** = record's SCP number → accepted on the next call-in → configured from the published version | *Create controller* from the row (serial, address filled in) → the Gateway connects to the record (§5.4); a serial mismatch is reported, not accepted. *Link to existing* is IP Client only |
| Before linking | Only identity is known. SIOs / readers cannot be read (404 / 407 need an accepted controller, and 404 reports configured SIOs). After linking, 404 / 407 (milestone 4d) show what actually answered — SIOs online, an OSDP reader's identity — to check the configuration against the hardware. Whether 404 also reveals **unconfigured** external SIOs: bench check, not relied on. | same |

**Both modes in one Gateway — supported.** Evidence:

- SDK §5.3.2: HID's example for command 12 creates an **IP Server** channel (cType 260) and an **IP Client** listener
  (cType 7, port 3001) in the **same driver**.
- SDK §3.2: command 11's `nPorts` / `nScps` are *limits* for channels and SCPs created dynamically (1–1024), not a mode
  choice. With 512 there is room for the listener plus one channel per IP Server controller.
- SDK §3.3.1: sending **1013** for an SCP ID tells the driver to **stop using that ID for incoming IP Client
  connections** — the driver has one SCP ID space shared by both modes. (Hence also: never send 1013 for an IP Client
  controller.)
- AeroChat: sends 11 once, then offers `start ipclient` (channel 44) and `start ipserver` (channel 257 + 1013 + 207) as
  independent commands in the same session.

**Rules that follow:**

1. One command 11; **one** IP Client listener (channel 44); **one channel per IP Server controller**, IDs never 44.
   Fixed in step 4e (2026-12-14): IP Server channels are numbered in memory per driver run, lowest free from 1, skipping
   the listener's command 12 `nChannelId` (§5.3), at most `nPorts` − 1 of them. `nPorts` limits how many channels exist,
   **not their numbers** (corrected 2026-12-19: driver 4.7.1.41 with `nPorts` 4 accepts channels 0, 44 and 32767).
2. SCP numbers are unique across both modes (one `ScpNumber` space in the database).
3. The driver assigns IP Client IDs itself (programmed ID if free, else first free — SDK §14.11), so the Gateway
   always addresses a connected controller by the **session's driver ID** (`ScpConnectionStates.SessionScpNumber`) and
   identifies it by **serial**, never by assuming the ID.
4. To keep fallback IDs away from record numbers, the Gateway sends **19** at start with a high range (see §5.3 and
   open item 16).
5. IP Server SCPs (1013 / 207) are created at Gateway start **before** the IP Client listener (12) opens, so their
   IDs are reserved before any controller calls in.

**Guide vs our choices** (recorded so nobody "fixes" them back):

| Item | Getting Started / AeroChat | Ours | Why |
|---|---|---|---|
| 1013 `nCommAccess` | 4 (report events at once) | **260** | +256 = events off until 303 (SDK §3.3.1), so the Gateway verifies first |
| `timer1` | 4000 ms | **3000 ms** | SDK §5.3 recommendation for TCP/IP |
| IP Client cType with certificate check + TLS required | guide lists **772** | **775** | SDK §5.3 table: 772 is the IP **Server** value; the guide's IP Client list is wrong there |
| 1013 non-default port | — | `"<ip>.<port>"` | SDK §3.3: a port other than 3001 is appended to the IPv4 address with a period |

### 5.1 Connection mode decision

**Target: IP Client mode with TLS** (controller dials the host). Rationale: multi-site rollout to a central host, one listening channel, NAT/firewall friendly. **IP Server mode** is supported (step 4e, 2026-12-14) for the bench (factory default) and for **taking over controllers that are already installed as IP Server** — the first POC customer's case: the Gateway connects to them without re-commissioning each one. Both modes run in one Gateway (§5.0). Study: `docs/IP_CLIENT_VS_IP_SERVER.md`.

### 5.2 Controller preparation (Configuration Manager)

| Setting | IP Client (target) | IP Server (lab) |
|---|---|---|
| Connection Type | IP Client | IP Server |
| Data Security | TLS if Available (POC) → TLS Required (prod) | TLS if Available |
| Host IP | host application IP | — |
| Port | 3001 | 3001 |
| Enable Peer Certificate | unchecked (POC) | — |

Accept → **Apply Settings, Reboot**.

#### 5.2.1 Controller commissioning (manual, once per controller)

Network and host-communication settings are **commissioned manually on the controller** by a technician, through the Configuration Manager. Our software **never changes them**.

| | |
|---|---|
| **Why manual** | Our software can only reach a controller that is already on the network and knows the host. Every network change takes effect only after a reboot (web "Apply Settings, Reboot", or SDK 913), and a wrong IP / gateway / host IP makes the controller unreachable → **manual on-site recovery** (DIP switches / RESET). Remote changes are therefore not offered. |
| **Factory access** | DIP 2 ON (others OFF) = factory communication defaults: **IP Server, static 192.168.0.251**, subnet 255.255.0.0, gateway/DNS 192.168.0.1, port 3001, TLS if available. DIP 1 ON = default login `admin` / `password` for 5 minutes. In factory-default modes the configuration is **not** saved to flash (X1100 install guide §6). |
| **Checklist** | 1. Laptop on 192.168.0.x → `https://192.168.0.251` (DIP 1 for login). 2. Change the default password. 3. Network: static IP (or DHCP) from SANS IT, subnet, gateway, DNS. 4. Host Comm: **IP Client**, Host IP = Gateway server, port **3001**, TLS if available (§5.2 table). 5. Auto-Save ON. 6. Apply Settings, Reboot. 7. **All DIP switches OFF**. 8. Optionally note the serial number from the label; the MVC takes it from the ID report when the controller is adopted (§3.7 rule 4). |
| **In our software** | The controller is identified by **serial number** (ID report), not IP. IP Client: no IP is entered; the network settings may be **read and displayed** after connection with **900** (read type 2 = network, 3 = host comm). IP Server (lab only): the controller IP is entered by the user because the Gateway connects to it (1013). Commands **902 / 903 / 913 are not used**. |

### 5.3 Startup sequence — IP Client

**Driver start (once per Gateway start):**

| # | Command | Purpose | POC values |
|---|---|---|---|
| 1 | **11** System Level Specification | Allocate driver structures | `11 512 512 0 0 1 0 0 0 0 0` |
| 2 | **018** Set IP Client Defaults *(optional)* | `e_max`, `poll_delay`, `offline_time`, **`provisioning_time`** = how long the driver waits for 1107 before detaching (default 15 s). Send right after 11. | defaults: `3 5000 15000 15000` |
| 3 | **019** Set IP Client ID Assignment *(once per driver start; cannot be changed without a driver restart)* | How SCP IDs are assigned to incoming controllers. Default: use the ID programmed in the controller (cmd 318); if taken, first free ID from the range start. Flags: decrement, no re-use, **No Hw ID** (ignore the programmed ID). Range 1–16383 and must hold **more IDs than `nScps`** of cmd 11. | **Sent since 4a (open item 16, option A):** `assignmentFlags` 0 (honour the programmed ID; decrement and no re-use can be turned on since 2026-12-18, No Hw ID cannot), range **10000–10999** (1000 > 512; saved on the Gateway driver page, §5.3), so fallback IDs never equal a record's SCP number (records 2–9999). Accepted by driver 4.7.1.41 |
| 4 | **12** Create Channel | Listen for controllers | `012 44 7 3001 0 3000 10000 "" 0` |
| — | IP Server controllers | If any exist: their **12 / 1013 / 1116 / 1107 / 1105 / 207** go here, **before** the listener's 12 in practice (§5.0 rule 5) | §5.4 |

**Where the driver values live (option B decided 2026-11-29; option A since 2026-12-18):** 11 / 19 / 12 are host-side
driver settings, not controller configuration. Since 2026-12-18 a user edits them on the **Gateway driver** page
(`/DriverSettings`): each command card has an **Edit** pop-up showing **every field of the HID structure in SDK order**, changeable or locked
with the reason (SDK §3.2, §14.11, §5.3). Changeable: 11 `nPorts` and `nScps` (separate, 1–1024); 19 `assignmentFlags`
bits 0–1, `lowScpID`, `highScpID`; 12 `nChannelId`, `cType`, `cPort`, `timer1`, `timer2` of the IP Client listener, and the
`cType` of the IP Server channels (they share `timer1` / `timer2`; HID uses `timer2` only for them). Locked: the fields HID
marks not used or factory use only (`DriverCommandFixedValues`), and 19 bit 2 No Hw ID (open item 16). The values are saved
in **`GatewayDriverSettings`** (one live row, Web-written, audited, row version; `Version` +1 per change; a *saved* flag per
command; migrations `AddGatewayDriverSettings`, `FullDriverCommandFields`) and checked as a whole on every save
(`DriverCommandValues`: 19 range 10000–16383 holding more IDs than `nScps`, 12 channel 0–32767, port 1–32767, …). **Nothing is sent when saving:**
the Gateway reads the row once when it starts the driver, sends 11 → 19 → 12 with it through `scpCfgCmndEx`, and keeps
those values for the whole run (`AeroDriver.Current`; the IP Server channel numbering uses them too). **Applied by a
manual Gateway service restart (decided 2026-12-18)**; until then the card shows *Restart to apply* with the saved
value. **The database is the only source (decided 2026-12-18):** when there is no row, a command was not saved yet, the row breaks
a rule (edited by hand) or the database cannot be read, the Gateway logs what to do and **does not start** (exit code 1,
before the driver is loaded); the page says which commands are missing. So SQL Server must be up before the Gateway:
set service recovery to restart it. `appsettings.json` section `Aero` keeps only `DebugFilePath` and
`CommandStatusTimeoutSeconds`. The Gateway reports the values it started with
(and `AppliedSettingsVersion`, null = a start before 2026-12-18), plus a 30 s heartbeat and a normal-shutdown time, to
**`GatewayDriverStates`** (one row, Gateway-written). The page shows running / stopped / not responding (no heartbeat for
90 s). There is no sign-in yet: anyone who can open the Web can change the listener port; restrict the forms to an
admin role when sign-in comes. Restarting **only the driver inside the Gateway** (203, then 11 / 19 / 12 again in the
same process) is not used until bench-verified (open item 39). Since 2026-12-02 the Gateway also reports the server's **IPv4 addresses** (`GatewayDriverStates.GatewayAddresses`,
migration `AddGatewayAddresses`; adapters that are up, no loopback / tunnel; re-read on every 30 s heartbeat), shown as "Listening … on <IP> · TCP
<port>". Command 12 has no local address field (SDK §5.3), so the listener is assumed to accept on all of them (HID does
not say; bench). A controller's Host IP must be one of them. **203 at Gateway stop is sent as `"203 0"`** (fixed
2026-12-02): SDK §3.5 discards a text command without an argument, so the earlier bare `"203"` likely never closed the
channels.

**Places in the driver (decided 2026-12-19):** IP Client and IP Server controllers share one driver, so they share both
limits of command 11. Counted from the database (`DriverUsage`), as the places that must be kept free, not a live count
from the driver:

| Counts as | Controllers (`nScps`) | Channels (`nPorts`) |
|---|---|---|
| The IP Client listener | – | 1 |
| IP Client record, online or not | 1 | – |
| IP Server record, online or not | 1 | 1 |
| IP Client controller without a record, pending or rejected, seen in the last 5 minutes (it holds a place until the driver drops it after ~15 s, then calls again) | 1 | – |
| IP Server address being contacted, even if nothing answers | 1 | 1 |
| IP Server controller already read, without a record (disconnected) | – | – |

- **Refused when a limit would be exceeded** (`DriverLimitCheck`): creating a controller record, changing one from IP
  Client to IP Server, adding an IP Server address, and reconnecting one. Saving command 11 with limits below what is
  needed is refused too.
- **Limits used:** those a running Gateway started with; when it is not running, the saved ones. No check before command
  11 is saved, so controllers may be set up first.
- **Shown** on the command 11 card, with a warning from 90 % and an alert when full; the command 11 form shows what is
  needed now.
- **Not checked:** an IP Client controller that calls in while the driver is full. The driver accepts calls by itself and
  HID does not say what happens then (bench).
- **Known corner case, left on purpose:** creating a record from an IP Client controller not seen for 5 minutes, while
  another pending one is calling, counts one too few.

An **i** button next to "Sent with `scpCfgCmndEx`" opens an explanation (structure-based vs string-based posting, the
11 / 19 / 12 structures with this start's values, and the wrapper's other driver commands 18 / 17 / 1013 / 207), each
part citing its HID source (Getting Started ch. 02–03, AeroChat sample, wrapper `enCfgCmnd`; SDK Specification by
section only). **Available controllers** (step 4a) is a section of the same page, below the commands, so the Gateway's
state and the controllers calling it are seen together; `/PendingScps` redirects there and keeps the Link / Reject /
Restore actions. **Create controller** (2026-12-02) opens the New controller form with the available controller's
**id** (`/Scps/Create?pendingId=`), not its serial: the form shows that controller (model, firmware, MAC, attention
notes) and fixes **serial, connection mode (IP Client) and model (X1100)** read-only; on save the service takes them from
the available controller again and ignores the posted values, and refuses when it was linked, rejected or removed
meanwhile. **Identity lock (option a):** a record's serial **and** connection mode cannot change once the serial came
from an available controller (a `PendingScps` row with that serial exists — created or linked from it) or the Gateway has
matched it (`MatchedAtUtc`); other fields stay editable. An IP Server record may still carry a serial (confirmed from its
ID report, §5 discovery), so the domain does not refuse serial + IP Server in general. Available / Linked / Rejected are tabs with counts; a row shows **attention chips** (factory-default or
default-login DIP, DIP changed since power-up, cards already stored, clock off by ≥ 1 min) without opening it. Each row
has an **expandable detail row** (added 2026-12-02; migration `AddPendingScpReportDetails`)
with more of the ID report (SDK §11.13.1), refreshed on every call-in: DIP switches at power-up and now, with their
X1100 / X1100C meaning (install guides step 6; bit 3 = switch 4 is assumed, the SDK documents bits 0–2), TLS status,
cards stored / capacity, clock offset vs the Gateway, hardware version (`device_ver`) and driver SCP ID. Rows stored
before that migration show "not recorded yet" (hardware version 0) until the next call-in; a linked row is no longer
refreshed, so it keeps the values from before it was linked. Not
available: the controller's IP (no reply carries it) and `hardware_id` (not in wrapper 4.7.1.32). The port is limited to 1–32767 because command 12
`cPort` is a `short`.

IP Client `cType` (SDK §5.3): **7** TLS if the controller accepts it (POC) · **263** TLS required · **519** + certificate verification · **775** TLS required + certificate verification · **1287** mutual TLS. (4/260/516/772/1284 are the **IP Server** equivalents — the Getting Started guide wrongly lists 772 under IP Client.) The controller's *Data Security* must match (SDK §15.5): 7 with None (**then unencrypted**) or TLS if Available, 263 with TLS Required, 1287 with Mutual TLS; 4 also allows AES. 519 and 775 are not in that table. No certificates are set up yet, so 519 / 775 / 1287 (and 516 / 772 / 1284) are not ready to use. `timer1` = 3000 ms is HID's recommendation for TCP/IP.

**Per controller connection:**

| # | Command | Purpose | Notes |
|---|---|---|---|
| 1 | — wait — | `SCPReplyCommStatus` + `SCPReplyIDReport` | The driver assigns `nSCPId` (ID programmed in the controller, else first free). **Never send 1013 in IP Client mode** — it tells the driver to stop using that ID for IP Client connections. |
| 2 | **1107** SCP Device Spec | **Accept** the controller — within `provisioning_time` (15 s) or the driver detaches it | §6.3 values. Unknown controllers are **not** accepted (§3.7 rule 4). |
| 3 | **1105** Access DB Spec | Must be the **next** command after 1107 | §6.3 |
| 4 | **1116** Daylight Saving | **Must precede the first 302 on every new IP Client connection** | Saudi: no DST entries needed, but the command is still sent |
| 5 | **302** Time Set | Sync controller clock; also downloads the DST table | Log the controller-vs-host clock difference from the ID report first (SDK §5.12) |
| 6 | **1853** / **1851** verify | Read structure allocations and the config marker in Remote Memory Storage | §3.7 rule 3. `1853 <scp> 4 5 6 7 8` (SIO, MP, CP, ACR): a count below the 1107 allocation → Failed "re-initialize required", nothing downloaded. `1851 <scp> 0 1`. A missing reply is not an error: verify is an optimisation, the run downloads everything |
| 7 | configuration (if out of sync) | §6 order, then **1852** to write the new config marker, then **211** `4` / `5` to save host and card databases to flash | One command at a time, each awaiting its CmndStatus; the first NAK / timeout stops the run. 211: `211 <scp> 0 4` host database, `211 <scp> 0 5` card database (SDK §5.7) |
| 8 | **303** Transaction Index | Transaction reporting is **always disabled** on IP Client connect — enable after verification | `303 <scp> -2` (resume from last reported); sent once per session after the first apply run, whatever its outcome |

### 5.4 Startup sequence — IP Server

| # | Command | POC values |
|---|---|---|
| 1 | **11** | `11 512 512 0 0 1 0 0 0 0 0` (`nPorts` = `nScps`) — the same command 11 as IP Client; both modes share one driver (§5.0) |
| 2 | **12** Create Channel | `012 <channel> 4 0 0 3000 15000 "" 0` — **one channel per IP Server controller**, numbered from 1, never 44 (the IP Client listener; §5.0 rule 1) |
| 3 | **1013** Create SCP | `1013 <scp> 0 260 3 5000 "<controller-ip>" "" 15000` — **260** = connect with transactions disabled until verified (SDK §5.11 recommendation; 4 = report immediately). Port other than 3001: `"<ip>.<port>"` (SDK §3.3). Reserves the SCP ID against IP Client use (SDK §3.3.1) |
| 4 | **1116**, **1107**, **1105** | **Before** 207 (SDK §5.11). Failures while offline are expected; they allocate the host-side structures needed to interpret transactions. 1107/1105 are sent again after connection. |
| 5 | **207** Attach SCP | `0207 <scp> <channel> 0` |
| 6 | — wait — | Comm Status + ID Report → serial must equal the record's, or the first one reported when the record has none (else: report, do not configure) → then the same steps 2–8 as IP Client (1107, 1105, 1116, 302, verify, configure if needed, 303); no 318 |

**Implemented in step 4e ✅ code (2026-12-14), bench pending** (`docs/plans/step-4e-ip-server-connections.md`):

- Driver start = 11 → 19 → every IP Server record (12 / 1013 / 1116 / 1107 / 1105 / 207) → 12 IP Client listener
  (§5.0 rule 5). `IpServerConnectionService` then re-reads the records every 10 s: added → connected; deleted, switched to
  IP Client, renumbered or readdressed → **208** detach → **015** delete SCP → **014** delete channel (→ reconnected with
  the new values). A number held by an online IP Client session is not created until that session ends.
- Host settings (`Aero`): `IpServerChannelType` (4 default; 260 / 516 / 772 / 1284), `IpServerRetryIntervalMilliseconds`
  15000 (`timer2`). 1013 address string: IP → `ip` / `ip.port`, host name → `name` / `name:port` (SDK §3.3); no AES
  password.
- The ID report on an IP Server SCP is matched **by record** (driver ID = record number), not by serial: the serial must
  equal the record's serial, or — for a record without one — the serial of the first accepted connection
  (`ScpConnectionStates.ReportedSerialNumber`, migration `AddReportedSerialNumber`). A mismatch is a problem row; nothing
  is configured and transactions stay off. Accepted → the IP Client steps 2–8; **no 318** (the host picks the ID in 1013).
- **Reading an available IP Server controller** (2026-12-15; migration `AddPendingIpServerControllers`: `PendingScps`
  serial nullable, connection mode, address, port, connecting flag, last error): a row that is connecting gets 12 / 1013 /
  207 **without** 1116 / 1107 / 1105, under a temporary SCP number above the command 19 range (11000 …, up to 16383). On
  the ID report the identity is stored and the connection removed (208 / 015 / 014), so nothing is configured and the
  controller is not held. No answer → the reason is shown and the driver keeps redialling until the row is removed. A
  serial already on the list keeps one row. Not proven without hardware: that an IP Server controller sends its ID
  report before any 1107 / 1105 (bench, open item 17).
- Probe check (2026-12-14, `tools/AeroSdkCompat --ipserver <ip>`): driver 4.7.1.41 accepts the 12 / 1013 / 207 and
  208 / 015 / 014 structures; an unreachable address gives one CommStatus *timeout* (status 1) for that SCP; an SCP
  number above the command 11 count (9998 > 512) is accepted.

### 5.5 Connection validation

On `SCPReplyIDReport`, record and log: device ID/model, firmware, serial, MAC, `db_max`, `db_active`, `tls_status`, DIP switch state, `scp_id`. Reject/alert if DIP switches are not all off or `tls_status` does not meet policy.

### 5.6 Reconnect behaviour

- Comm status changes arrive as local driver messages (`enSCPReplyCommStatus`) and as `TypeSys` transactions (1:2 host offline, 1:3 host online).
- On reconnect: 1107 → 1105 → 1116 → 302, then **verify** (SDK §5.13–5.14): ID report (serial, firmware, `db_active` vs host card count) + **1853** structure allocations + **1851** config marker in Remote Memory Storage. Reload only what is out of sync (§3.7 rule 3). Then **303 -2**: the controller resumes from the last *reported* transaction; the host still de-duplicates on `(ControllerId, TransactionSerial)`.
- The controller keeps its configuration across power cycles when Auto-Save is ON and DIP switches are off (§2); the Gateway additionally issues **211** after a configuration download.

---

## 6. Configuring the controller

### 6.1 Order (from SDK spec §5.15 and Getting Started ch. 04/05)

```
1107 SCP device spec → 1105 cardholder DB spec → 1116 DST → 302 time
→ 108 MSP1 driver(s) → 109 SIO (enable = OFF) → 110 inputs → 111 outputs → 112 readers
→ 113 monitor points → 114 control points → 115 ACRs → 109 SIO again (enable = ON) → 308 ACR mode per ACR
  (clears of removed objects, §3.7 rule 3a, run inside the same steps: 109 off, 112 OSDP clear, 113/114/115 with SIO −1, 308 mode 1)
→ 1102 card formats → 1104 holidays → 3103 time zones → 2116 access levels → 8304 cards
→ 1852 write config marker (RMS) → 211 save host (4) and card (5) databases to flash
→ 401/403/404/407 status checks → 303 enable transactions (if disabled)
```

Sending 109 first with `enable` off and again after 115 with `enable` on avoids spurious change-of-state transactions (SDK spec §5.15).

**308 after 115 (2026-11-30):** 115 `default_mode` is "the mode the ACR is set to under warm start" (SDK §8.2 field 33); the current mode changes only with bit 7 (firmware-dependent) or command 308. Without it, publishing "Card only → Locked" would leave the door in Card only until the controller restarts. The download therefore ends with 308 per ACR (entry and paired exit ACR) = the door's access mode. Side effect: a download resets a temporary mode an operator set with 308 — acceptable, because a download runs only when the published version changes.

### 6.2 Time

- Saudi Arabia: **UTC+03:00, no DST** → `gmt_offset` = `-1 × (3 × 3600)` = **-10800**, `nDstID` = **0**.
- Send **302** (`302 <scp>`, host UTC) on every (re)connect and daily (daily sync implemented 2026-12-03: the Gateway re-sends 302 every 24 h to each connected controller, never during an apply run; see `AccessControll_App_poc/HID-CONFIGURATION-REVIEW.md`).

### 6.3 SCP and cardholder database (POC values)

**1107 — SCP Device Specification**

| Field | Value | Why |
|---|---|---|
| nMsp1Port | 3 | internal + 2 RS-485 |
| nTransactions | **60000** | HID recommends ≥ 60000 to maximize memory (≈ 58,000 actually stored); covers "~50,000 events offline" (MoM) |
| nSio | 32 | |
| nMp / nCp | 615 / 388 | X1100 max |
| nAcr | 64 | X1100 max |
| nAlvl | **5000** (decided 2026-12-16; the code still sends **255** until L3 is built) | HID maximum 32,000. Dated levels use extra numbers (§3.8 rule 7e). Must be changed before rollout: later it needs a reset (§3.7 rule 4a) |
| nTrgr / nProc | 1000 / 1000 | |
| gmt_offset | **-10800** | UTC+3 |
| nDstID | 0 | no DST |
| nTz / nHol | 255 / 100 | |
| nTranLimit | 10000 | unreported transactions |

**1105 — Access Database Specification**

| Field | Value | Why |
|---|---|---|
| nCards | 100000 | Verify against record size with HID Card Size Calculator (`HID Doc/Extracted/Tools/Tools/hidaerocardsizecalculator_1_0_0_6`) |
| nAlvl (per card) | **32** | Removes IDCube's 8-groups-per-card limit |
| `nPinDigits` | 64 + PIN length (default 4 → **68**) | Card ID size code 4 = **64-bit** card number (SDK §10.3.3; corrected 2026-12-17, this row said 4 bytes). **PIN length** is the longest PIN a card can have: 4–15 digits, chosen on *Add controller* (Advanced — memory allocation) and fixed afterwards, because changing it needs a reset (301) that erases the cards (§3.7 rule 4a). Use one length on all controllers. Our own software still limits card numbers to 32 bits (`WiegandLayout`), to be reviewed with the SANS cards (§12 item 4). Duress PIN: HID's default, see §7.6 |
| Issue code | yes | lost-card replacement |
| Activation / deactivation date | 2 (date + time) | handover activation, expiry, suspension |
| Use limit | yes | visitor cards (later) |
| Host response timeout | 5 s | |
| Exception list | yes | |

**Controller memory (2026-12-16).** HID's sample ID reports (Getting Started ch. 03, X1100A and X1100C) show `ram_size`
16,777,216 bytes (16 MB), the memory available for the card database (SDK §11.13.1), and `ram_free` 5,577,216 with
100,000 cards reserved, i.e. 112 bytes per card. By the SDK §10.2 formula our 1105 layout takes 76 bytes per card with
`nAlvl` 255 and 108 with 5,000 (above 256 levels, each of the 32 level slots takes 2 bytes). Adding the 8 bytes seen in
the samples (**our estimate**, not documented by HID), 100,000 cards need about 8.4 MB or 11.6 MB (corrected 2026-12-17 for the 64-bit card number; a PIN above 4 digits adds at most 6 bytes before rounding). The 5,000 levels
themselves may take another 0.3–0.6 MB (our estimate), so they should fit with about 5 MB free. Bench: §12 item 34. The **controller page will show** total and free memory from the ID
report (not built yet).

### 6.4 Hardware objects (POC)

```
# MSP1 driver 0 → internal SIO
108 0 <scp> 0 3 0 90 0 0
# SIO 0 = X1100 internal (model 196), first pass disabled
109 0 <scp> 0 7 4 4 196 0 0 -1 0 0 0 0 0 3 0
# Inputs: 0 door contact (NC), 1 REX (NO), 4 tamper, 5 AC fail, 6 battery fail
110 0 <scp> 0 0 0 4 0
110 0 <scp> 0 1 1 4 0
# … per wiring
# Outputs: 0 door strike
111 0 <scp> 0 0 0
```

Final input/output assignment follows the actual door wiring at the SANS test bench — record it in §4 when known.

**Points in the application (step 3a):** every SIO is stored with all of its physical inputs and relays (hardware
catalog). Defaults: every input normally open (as in HID's X1100 samples, Tamper / AC fail / Battery fail included), none supervised,
**none monitored** — no events from contacts that may not be wired, so monitoring
(→ command 113) is switched on per input once the installer confirms the wiring
(`docs/plans/tamper-ac-battery-inputs.md`). Relays default to a 1 s pulse (→ command 114 for auxiliary use).

**Input processing order — 109 `flags` 0x20 (2026-12-02):** SDK §6.3.1 — an SIO processes its inputs from low to high
number, so when the exit button is wired to a higher input than the door contact and both change together, the opening
is seen before the REX and reported as **forced open**. HID's typical wiring (contact IN 1, exit button IN 2) is that
case. The compiler sets `flags` 0x20 (high-to-low) on an SIO when every door with its contact and exit button on that
SIO has the button on the higher input; doors wired both ways on one SIO keep `flags` 0 and the workspace warns to rewire
(`InputScanOrders`, shared by compiler and workspace).

**RS-485 addresses 0–31 (2026-12-02):** SDK §6.3 field 16 and the X100 / X200 / X300 install guides (DIP switches 1–5)
allow addresses **0–31**; the SDK §6.2 table limits a port to **16** boards. Both are enforced (`SioPanel.MaxRs485Address`
= 31, `MaxSiosPerRs485Port` = 16). Note: the internal SIO is number 0 and 1107 `nSio` = 32, so a controller takes 31
external boards; HID's samples number the internal SIO 32 with `nSio` 33 to reach 32 — not worth a re-initialization
for the POC.

**IO MODULE IN / OUT and termination (2026-12-06):** on the X100 / X200 / X300 the IO MODULE **IN** and **OUT**
terminals "are the same port and are internally connected" (install guides §2): one RS-485 connection per board, OUT only
continues the bus to the next board (daisy chain). The I/O boards view therefore draws one connection per board and does
not mark OUT as used — the physical order on the cable is not known to the host. The termination jumper's IN / OUT is a
different thing: **IN** (terminated) only on the first and last device of the bus, **OUT** on the boards in between; the
X1100's J5 (port 1) / J9 (port 2) go to IN only if the X1100 is an end of the bus (X1100 guide step 1). Shown as a hint in
the I/O boards view. **IN vs OUT and the cable order make no difference to the SDK commands** (shown in bold on each SIO
card): 108 configures a whole port and 109 identifies a board by `port` + `address` only (SDK §1.2.1 multi-drop, §6.2,
§6.3); 404 reports no topology, only `com_status`, `com_retries` and identity per board. Recording the cable order
(documentation only) was considered and is on hold until real boards are on the bench.

**Board DIP switches (2026-12-06):** switches 1–5 = RS-485 address in binary (switch 1 = 1 … switch 5 = 16), 6–7 = speed,
8 not used (X100 / X200 / X300 install guides, DIP switch configuration). The compiler's 108 for the RS-485 ports sends
baud **−1 = 115,200 bps** (SDK §6.2), so every external board needs **6 OFF, 7 OFF** (9,600 = ON/OFF, 19,200 = OFF/ON,
38,400 = ON/ON). Each SIO card in the I/O boards view draws all eight switches with ON / OFF for its address and speed.

**Door inputs are never monitor points (2026-11-30):** a door contact or exit button is read by its door's ACR (9:x door
events, 8:x REX). A monitor point on the same input would report every door cycle a second time as 7:x. The domain
clears *Monitored* when an input becomes a door contact / exit button and refuses to monitor it while a door uses it;
the compiler skips such inputs (113), matching the workspace's point roles (`PointRoles`).

---

## 7. Readers and doors

### 7.1 Reader specification — Command 112

**Both connections are required: OSDP and Wiegand (user, 2026-12-17).** Wiegand is not a fallback. Each reader has its own
choice, and one controller can have both kinds. Every change to readers, access points, card formats, status or commands
must work for both, be checked against the SDK documents for both, and be tested on the bench with both.

| | OSDP | Wiegand |
|---|---|---|
| 112 LED mode | 7 | 1 |
| 112 keypad mode | 0: keys arrive over OSDP | 2 (HID 4-bit) with a keypad, otherwise 0. The SDK has other keypad formats (§6.7); they are not offered |
| 112 `osdp_flags` | speed, address, Secure Channel | 0 |
| Readers per terminal | two, with different addresses and the same speed | one |
| Encryption | Secure Channel, then Link reader | none |
| Switching a published reader | to OSDP: the normal 112 | to Wiegand: the compiler first sends 112 with LED mode **10** (clear OSDP), then the Wiegand 112 (bench: open item 18c) |

The reader **model** is never sent: 112 has no field for it. It only decides whether the reader has a keypad.

**OSDP:**

| Field | Value | Meaning |
|---|---|---|
| dt_fmt | 1 | Not used for OSDP; HID's OSDP sample (`aero_config_files/04_four_osdp_readers.ini`) sets 1 = D1/D0, so we do too |
| keypad_mode | 0 | Keys arrive over OSDP |
| led_drive_mode | **7** (`IDRDR_L_OSDP`) | Enable OSDP device interface |
| osdp_flags | bits 0–2 baud, bit 3 no-discover, bit 4 tracing, bits 5–6 address, bit 7 Secure Channel | `0` = defaults (9600 baud, address 0) |

```
# Reader IN on SIO 0 reader 0, OSDP, 9600, address 0 (what the compiler sends: dt_fmt 1, baud code always explicit)
112 0 <scp> 0 0 1 0 7 1 0
# Reader OUT on SIO 0 reader 1, OSDP, 9600, address 1, Secure Channel → 1 + (1<<5) + 0x08 + 0x80 = 169
112 0 <scp> 0 1 1 0 7 169 0
```

Target for production: **OSDP Secure Channel ON** (bit 7). For first bring-up use defaults + tracing (bit 4) to diagnose.

**Secure Channel = "no discover" + linking (2026-11-30).** HID's sample `04_four_osdp_readers.ini` sets Secure Channel
together with **no discover** (0x08; flags 140 / 172) and then puts each ACR into **linking mode** with **308 mode 29**
(30 aborts; SDK §8.8), which pairs the reader with the controller. The compiler therefore adds 0x08 whenever Secure
Channel is on, and the Readers view offers **Link reader / Abort linking** for an OSDP Secure Channel reader on an
access point (published). It is an operational command through the outbox (§3.7 rule 9), sent to the reader's ACR
(entry ACR or paired exit ACR); "Done" means the controller accepted 308 — linking then ends by itself when the reader
is linked or the controller's linking time runs out. Link once after publishing and again after replacing a reader.
Bench: open item 18.

**Reader terminal rules (2026-11-30; open item 14).** Slots 0 / 1 are the READER 1 / READER 2 terminals; slots 2 / 3
are a second OSDP device on the same terminals. The domain (`ReaderTerminals`) refuses: a Wiegand reader on slot 2 / 3;
a Wiegand reader sharing a terminal with any other reader; two OSDP readers on one terminal with the same address or
different speeds (one RS-485 line). The workspace flags older data that breaks these rules.

**Keypad:** set from the reader model (§2), for OSDP readers too. It changes 112 only for Wiegand (`keypad_mode` 2);
for OSDP it only tells the access point checks that a PIN mode can work there. HID's ordering guide (PLT-02630, 2021)
gives 4-bit as the standard keypad output; check readers ordered with a special configuration. Bench: PIN entry on a
20K / 40K / 40T over both connections.

**Wiegand:** `112 0 <scp> 0 0 1 <keypad> 1 0 0` (`dt_fmt` 1, LED mode 1 bicolor, `osdp_flags` 0). The reader's output must match a
card format (1102); the layouts come from the SANS sample cards (open item 4).

### 7.2 LED / buzzer

- **122** reader LED/buzzer function specs, **315** reader LED mode, **325** temporary LED control (e.g. visitor feedback).
- **337** OSDP passthrough for reader-specific OSDP commands if needed.

### 7.3 ACR — Command 115 (door)

| Field | POC value | Notes |
|---|---|---|
| access_cfg | 0 single / paired for IN+OUT | |
| rdr_sio / rdr_number | 0 / 0 (IN), 0 / 1 (OUT) | |
| strk_sio / strk_number | 0 / 0 | door strike relay |
| strike_t_min / max | 1 / 5 s | |
| strike_mode | 1 (`ACR_S_OPEN`) | release on door open |
| door_sio / door_number | 0 / 0 | door contact |
| **dc_held** | **150–300** | Door-held-open alert 5–10 min (MoM). SDK §8.2: unit is **2 seconds** (1–32767); the UI stores seconds and the compiler sends seconds ÷ 2. |
| rex0 | SIO 0 input 1 | |
| cd_format | bitmap of defined formats | |
| default_mode | 5 card only (POC) | 8 = card or PIN if the reader has a keypad. Mode after a warm start only — the download follows 115 with **308** = same mode (§6.1) |
| default_mode (exit ACR) | the door's **exit reader mode**, default 5 card only | **2026-12-02:** the paired exit ACR has its own mode (`Doors.ExitAccessMode`, set exactly when there is an exit reader). SDK §8.2: the two readers of a pair need not operate in the same mode — a keypad-less exit reader on a Card-and-PIN door stays Card only instead of locking people in. 308 uses the same value. Versions published before this keep the door's mode (snapshot field absent). The workspace warns when the exit mode needs a PIN and the exit reader has no keypad. |
| offline_mode | **3** Locked, REX active | **Decided 2026-12-02** (open item 6): when an SIO loses its controller the door stays locked but the exit button still releases it. The guide's 1 (disabled) also disables REX; HID's sample files use 2 (unlocked). Only 1–4 are valid offline (the SIO holds no cards). Applies from the next publish. |

### 7.4 Card formats — Command 1102

Every field explained in simple words: [CARD_FORMATS.md](CARD_FORMATS.md).

The bit layout a reader sends must be **discovered**, not assumed:

1. Before any format is defined, present each SANS sample card → `TypeCardBin` **3:1** transaction (raw bits + bit count).
2. Derive layout (length, facility code, card number, parity) and define with **1102**. Baseline example — H10301 26-bit, facility 99:
   `1102 0 <scp> 0 99 0 1 0 26 13 0 13 13 8 1 16 9 0 0`
3. Present again → expect **5:5** ("not in card file") with decoded facility + card number.

Max 8 formats per ACR; each facility code is a separate format.

**Implemented (2026-12-03, step 5-thin):**

- Formats are **system-wide**: every controller gets every format under the same number (0–7, host-allocated, a removed
  format's number is reused), and every ACR (entry and paired exit) gets `cd_format` = bitmap of all defined formats.
  A format change is configuration: it shows as an unpublished change on every controller and reaches each one with its
  next published version. The snapshot field is omitted when no format exists, so versions published earlier keep their
  JSON, hash and command hash.
- 1102 is sent after the 308s (§6.1 order); numbers an earlier version defined and this one does not are disabled with
  `function_id` 0 (`CFMT_F_NULL`, SDK §8.7.3) — same rule as §3.7 rule 3a.
- Facility code: a value is checked; empty = not checked, sent as **−1 together with flags bit 1 (0x02, "suppress
  facility code checking")**. −1 alone is still checked: bench X1100A 2026-12-23, a 331 with facility 0 on a format with
  facility −1 and flags 0 was rejected 5:3 "invalid facility code". The compiler adds the bit; the stored format keeps the
  flags the user chose. Limits follow our 1105 record (§6.3): card number ≤ 32 bits, issue code ≤ 8 bits.
- Presets are HID's own 1102 examples (SDK §8.7.4, Getting Started ch. 05): H10301 26-bit, H10304 37-bit, H10302 37-bit
  (flags 2, low 32 bits of the card number). Verified: H10301 facility 99 compiles to exactly the string above.
- **Card reads**: the Gateway logs every 3:x, 5:x / 21:x / 37:x / 53:x and 6:x / 22:x / 38:x transaction with its raw
  bits or decoded format / facility / card / issue code (32-bit values read unsigned). The `CardReads` table and the
  Web *Card reads* page (raw bits tried against presets and defined formats) were removed 2026-12-18; to find a
  reader's format, read the raw bits from the Gateway log.

### 7.5 Schedules and access levels

- **1104** holidays (type mask), **3103** time zones (1–12 intervals, day mask includes holiday bits), **2116** access levels (`tz[acr]` = timezone, 0 = no access).
- **From access level to controller (2026-12-15, names updated 2026-12-16):** the Gateway turns each access level (§3.8)
  into one 2116 level on every controller that has a door in its reader groups: entry ACR = the schedule's time zone,
  exit ACR (*Leaving*) = TZ 1, other ACRs = 0. Reader groups and access groups are never sent.
  Temporary access for employees uses its own level with a date range (**124**; §3.8 rule 7e). HID's temporary level is not used: 1105 does
  not reserve it (`bUpgradeDate` 0) and adding it needs a controller reset.
- **Order:** giving access = time zones → levels → cards. Removing access = cards → levels.
- Ramadan = a holiday entry of its own type with its own hours. A shift over midnight = two intervals.
- POC: TZ 1 = 24×7; AL 1 = ACR 0 + ACR 1 on TZ 1.

### 7.6 Credentials

- **PIN** (2026-12-17): sent with the card in 8304 (step 8, not built), at most the controller's PIN length (§6.3). At *card and PIN* access points HID also accepts a **duress PIN** without any setting: the last digit one higher (9 becomes 0; SDK §8.1.4). What it must trigger is §12 item 38.
- **8304** add/update card (requires firmware ≥ 1.30.0 and driver ≥ 4.7.1.32; otherwise 5304). Fields follow the 1105 layout.
- A card goes only to controllers where the person has at least one door, with that controller's level numbers: those
  of the person's access groups, direct access levels and dated levels, at most 32 (§3.8 rule 7d).
- Visitors and contractors: the approved period is the card's activation / deactivation date (§3.8 rule 7e).
- **1220** personal exception per card: ACR + time zone, 0 = blocked; overrides levels. Already reserved in 1105.
- **3305** delete card, **1709** read card record, **3323** use limit, **343** card cleanup.
- Suspension = clear active flag or set deactivation time; replacement = new issue code (one active card per employee — MoM).

### 7.7 Face recognition — parked

Not in this phase (§1.3). The design is in [parked/VL70LF.md](parked/VL70LF.md).

---

## 8. Communicating with the controller

### 8.1 Message loop

`SCPReplyMessage.GetMessage()` → `ReplyType`:

| ReplyType | Meaning | Handling |
|---|---|---|
| 2 CommStatus | driver-local connect/disconnect | update controller online state |
| 3 NAK | command rejected | fail the tagged command, log NAK reason |
| 4 IDReport | controller identity | §5.5 |
| 6 TranStatus | transaction log status | resume bookkeeping |
| 7 Transaction | event from controller | persist → dispatch |
| CmndStatus | OK/fail for a posted command | complete the tagged command |
| Sr* (status replies) | responses to 40x requests | update live state |

From 2026-12-07 to 2026-12-18 every reply was stored (`ControllerTransactions`, `DriverMessages`, step 9a part 1). That activity log was removed on 2026-12-18; replies are written to the Gateway log only, until step 9 stores transactions again.

Persist the last processed transaction **serial number** per controller; use **303** to resume after reconnect. Use **214** demand-poll mode if user commands are starved during large backlogs.

### 8.2 Transactions the POC must handle

Notation `[type:code]` (SDK spec §11.10).

| Type | Name | Use |
|---|---|---|
| 1 | TypeSys | host comm online/offline (1:2 / 1:3), diagnostics |
| 2 | TypeSioComm | SIO online/offline |
| 3 | TypeCardBin | raw card data (format discovery, 3:1 invalid format) |
| 5 | TypeCardFull | decoded card, access denied reasons (5:5 not in card file …) |
| 6 | TypeCardID | access granted/denied with cardholder (6:1 deactivated card …) |
| 7 | TypeCoS | monitor / control point / reader-tamper change of state |
| 8 | TypeRex | REX and host-initiated unlock (8:2, 8:5) |
| 9 | TypeCoSDoor | door forced (accesspoint_status 0x04), held open (0x10) |
| 12 | TypeActivate | time zone active/inactive |
| 126 | TypeAscii | controller diagnostic text |

Unknown types are logged, never dropped. (Storing all 32 wrapper types with their body fields as JSON — `ControllerTransactions`, `TransactionDetailMapper` — existed 2026-12-07 to 2026-12-18 and was removed with the activity log.)

### 8.3 Status requests

| Cmd | Purpose |
|---|---|
| 401 | ID report |
| 402 | transaction log status |
| 403 | SIO comm drivers (MSP1) |
| 404 | SIO status (`com_status` 5 = online) |
| 405 / 406 | monitor / control point status |
| 407 | ACR status incl. reader online/offline and OSDP reader identity (vendor code, model, serial, firmware) — used to detect "online but not reading" |
| 408 | time zone status |

### 8.4 Control commands

| Cmd | Purpose |
|---|---|
| 311 | momentary unlock (remote door open) |
| 307 | control point on/off/pulse |
| 308 / 334 | ACR mode (locked, card only, card+PIN …) / temporary mode |
| 309 / 310 | forced-open / held-open mask |
| 329 | host response (host-decided access, if used) |
| 331 / 342 | host-simulated card read (testing without a physical card). Implemented 2026-12-05 (plan `docs/plans/simulate-card-read.md`), **removed 2026-12-18** with the Card reads page: not available now |

---

## 9. Data persistence (host)

**Development database:** local SQL Server default instance (`localhost`, MSSQLSERVER), Windows Authentication, database **`AccessControl_poc`**. Connection string key `ConnectionStrings:AccessControl`, supplied via user-secrets in Web and Gateway — never committed. (User decision, overrides the standards' "SQL Server in a container" default.)

Minimum tables for the POC: `Organizations` ✅, `Cities` ✅, `Locations` ✅ (was `Sites`), `SecurityLevels` ✅, `Scps` ✅ (connection mode, serial, IP/port, `Allocation_*` columns, `PublishedVersion`), `ScpConfigVersions` ✅ (published by / at, snapshot JSON + hash, compile result), `ScpConfigCommands` ✅ (compiled list per version), `ScpApplyRuns` / `ScpApplyResults` ✅ (apply log), `ScpConnectionStates` ✅ (Gateway-written: online, last ID report, applied version, apply state), `PendingScps` (step 4a), `GatewayDriverStates` ✅ (Gateway-written: driver start values, applied settings version, heartbeat, §5.3), `GatewayDriverSettings` ✅ (Web-written: saved 11 / 19 / 12 values, one live row, applied at the next Gateway start, §5.3), `ScpHardwareStates` ✅ (Gateway-written: last 404 / 407 status per SIO, input, relay, reader, door; step 4c), `SioPanels` ✅, `InputPoints` ✅, `OutputPoints` ✅, `Readers` ✅, `Doors` ✅, `InputPoints`, `OutputPoints`, `Doors`, `Readers`, `CardFormats`, `Schedules`, `Holidays`, `ReaderGroups`, `AccessLevels`, `AccessGroups`, `Cardholders`, `Credentials`, `AccessEvents` (raw + decoded transaction, controller serial number, UTC time, received-at; unique `(ControllerId, TransactionSerial)`), `ControllerCommands` ✅ (outbox: intent = kind + ACR + target name, status Pending/Sent/Succeeded/Failed, session driver ID + tag, failure reason, requested by / at; migration `AddControllerCommands`, which also recompiled every version and un-monitored door inputs; first kind = OSDP reader linking, 2026-11-30). All follow the auditing/soft-delete/rowversion rules in code-style. `AccessEvents` are append-only and keyed by host IDs so replacing a reader does not lose history.

---

## 10. Security

- TLS on host ↔ controller (IP Client cmd 12 `cType` 7 for POC; 263 / 775 / 1287 for production — §5.3).
- OSDP Secure Channel between the controller and OSDP readers in production; Wiegand readers have no encryption.
- SIO ↔ SCP traffic is AES-encrypted by default.
- Change the controller's default web credentials; never commit controller passwords, IPs of production sites, or certificates. Use user-secrets / environment variables (`Aero__…`).
- The HID SDK specification is **HID confidential (NDA)**: do not publish it, its text, or the driver package outside the project.

---

## 11. Bench verification checklist

| # | Check | Expected |
|---|---|---|
| 1 | Driver loads, cmd 11 OK | no exception, CmndStatus OK |
| 2 | Controller connects | CommStatus 2 "Communication OK", ID report logged |
| 3 | 1107 within 15 s (IP Client) | connection stays up past 15 s |
| 4 | 404 | SIO 0 `com_status` 5 |
| 5 | 407 | ACR 0/1 configured, readers online; an OSDP reader shows its identity |
| 6 | Unknown card | 3:1 (no format) → after 1102: 5:5 |
| 7 | Enrolled card | 6:x granted, strike pulses, door transactions |
| 8 | 311 | 8:5 host-initiated unlock |
| 9 | Door held open > `dc_held` | 9:x with held-open status |
| 10 | Unplug network 5 min, swipe cards, reconnect | buffered transactions received once, in order |
| 11 | Reboot controller | host reconnects and reconfigures without manual action |

Tools for cross-checking: HID Aero Panel Tester and Command Decoder (`HID Doc/Extracted/Tools/Tools`), AeroChat sample.

---

## 12. Open items

Questions ready to send to SANS and HID: [`questions/`](questions/README.md).

Older plans and examples name the VL70LF as the reader; read it as *a reader* (§1.3).

| # | Item | Owner |
|---|---|---|
| 1, 24, 25, 26 | **Parked 2026-12-17** with the VL70LF: reader details, Aero support and face-match output, REST API, biometric data policy. Kept in [parked/VL70LF.md](parked/VL70LF.md) | — |
| 2 | Controller variant and firmware (X1100A vs X1100C; ≥ 1.30.0 for cmd 8304) | NERA on receipt |
| 3 | Bench wiring: which inputs/outputs are door contact, REX, strike | NERA |
| 4 | Sample cards and their bit layouts / facility codes | SANS |
| 5 | **Password for `HID_aero_4_8_1_3.zip`** (all inner files encrypted) → run `tools/AeroSdkCompat` with `-p:AeroSdkVersion=4.8.1.3`; standardize on 4.8.1.3 if it passes | NERA / HID |
| 9 | Run the probe against the real X1100 (`--listen --accept`) to confirm reply decoding on .NET 10 | NERA on receipt |
| 10 | Product / solution name (placeholder `AccessControl`) | NERA |
| 11 | Gateway hosting: which Windows server, service account, firewall rule for TCP 3001 | NERA / SANS IT |
| 6 | ✅ **Resolved 2026-12-02** — `offline_mode` **3** (locked, exit button still works) for every ACR (§7.3). Still open: local activation during outages beyond this (MoM) | SANS Security |
| 7 | Exact `dc_held` value (5 or 10 min); unit resolved: 2-second units (SDK §8.2) | SANS Security |
| 8 | IP Client TLS certificate strategy for production (263 / 775 / 1287 mutual TLS, peer certificate) | NERA / SANS IT |
| 14 | Reader number ↔ board terminal: the application assumes reader 0 = READER 1, reader 1 = READER 2; slots 2-3 (`nReaders = 4`) allowed but their physical meaning (second OSDP device on a terminal?) is unconfirmed. Evidence (2026-11-25): HID's `04_four_osdp_readers.ini` wires reader 0 / 2 to port 1 and 1 / 3 to port 2, at OSDP address 0 / 1 — i.e. slots 2-3 are the second OSDP device on each terminal. Since 2026-11-30 the domain enforces this reading (§7.1 terminal rules). Confirm on the bench | NERA on receipt |
| 15 | ✅ **Resolved 2026-11-24** — door with an exit reader = two **paired ACRs** (SDK §8.1.3; `altrdr_*` is for two read heads on one side, not in/out). See §4 and `docs/plans/step-4-publish-and-provisioning.md` §4.1 | — |
| 13 | Bench-verify **1116 with no DST**: the Gateway sends one past entry (2000-01-01 → 2000-01-02) because HID requires 1116 before the first 302 on every IP Client connection; confirm the controller returns OK (a NAK is logged and the sequence continues) | NERA on receipt |
| 12 | Bench-verify the SCP ID flow: after **318** on an adopted controller, does the driver use the new ID only after reconnect (detach 208 → reconnect)? Since 4c (2026-12-03) the apply engine does not download while the session's driver ID differs from the record's SCP number (the compiled structures carry the record's number): the run is recorded as Interrupted "applied once it reconnects as SCP n" | NERA on receipt |
| 20 | Bench-verify the **4c apply engine** (2026-12-03): (a) first connect → run log 1853 / 1851 / configuration / 1852 / 211 all OK, *In sync*; reconnect → UpToDate, nothing downloaded; (b) the 1853 reply's `nRecords` equals the 1107 counts (SIO 32, MP 615, CP 388, ACR 64) — if the X1100 reports other numbers the "re-initialize required" rule needs adjusting; (c) the 1851 reply returns the 40-byte marker at offset 0 (`MemoryReadReply` is logged in hex); (d) pull the cable mid-download → Interrupted, next connect downloads again; (e) publish while online → run within ~5 s | NERA on receipt |
| 16 | ✅ **Decided 2026-11-25: option A, implemented in 4a** — 19 sent at driver start (range 10000–10999), `Scp.MaxScpNumber` = 9999, sessions addressed by driver ID and identified by serial; bench: a pending controller should receive an ID from the range (item 17). Background: the driver gives an IP Client controller its programmed ID if free, else the first free ID (SDK §14.11), so a factory-new controller (ID 1) can take an ID equal to a record's SCP number while that controller is offline, and a later **1013** for an IP Server record with that number would conflict. Proposal: send **19** at driver start with default flags and range **10000–10999**; lower `Scp.MaxScpNumber` from 16383 to **9999** (today's domain limit overlaps the range — dev data: SCP 1234, fine); create IP Server SCPs before the listener opens; always address a session by its driver ID and identify by serial (§5.0 rules 3–5). Alternative: flag **No Hw ID** (always assign from the range) — no collisions at all, but driver IDs then never equal record numbers and **318** loses its purpose. | Decision: us (4a); bench: NERA |
| 18 | Bench-verify the 2026-11-30 SDK-review changes: (a) 308 after 115 changes the current ACR mode (407 mode); (b) a cleared ACR (115 all links −1, 308 mode 1) neither reads nor unlocks; 113 / 114 with SIO −1 stop the point; 109 `enable` 0 stops polling a removed board; (c) 112 LED mode 10 clears an OSDP slot before a Wiegand 112; (d) Secure Channel on an OSDP reader (Signo): flags + 0x08, Link reader (308 mode 29) pairs it, reader online with Secure Channel in 407, and how long linking mode stays open | NERA on receipt |
| 21 | **Dropped 2026-12-18** (feature removed). Was: bench-verify the **simulated card read** (2026-12-05, §8.4): (a) 342 H10301 with no card format → 3:1 with exactly the bits sent (bit order in `raw_data`) and command status OK; (b) after publishing H10301 → 5:5 with the decoded facility / card; (c) 331 with format 0 → the same 5:5 without a 3:1; (d) a 342 / 331 whose `e_time` has passed → NAK, or accepted and ignored?; (e) still works with the reader unplugged?; (f) after cardholders (part 3): 6:x granted, the strike operates | NERA on receipt |
| 22 | **On hold 2026-12-18** (activity log removed; reuse these checks when step 9 stores transactions again). Was: bench-verify the **controller activity log** (step 9a part 1, 2026-12-07; plan §7): (1) connect → Connection online + ID report rows, command statuses of 1107 / 1105 / 1116 / 302 / 303 present; (2) card read, exit button, door forced, door held → one `ControllerTransactions` row each with its body JSON (`ap_status` 0x04 / 0x10); (3) board unplugged / replugged → 2:x transactions and SIO status messages; (4) Gateway network unplugged 5 min during events → backlog stored once, no duplicates; (5) SQL Server stopped 1 min during traffic → nothing lost; (6) 402 / the TranStatus after 303 → `last_rprtd` / `last_loggd` match the newest stored serial; (7) driver debug file agrees with the Command status rows; (8) with an input ticked Monitored (113): trigger it → one 7:x row whose Source names that input (source type 7, number = position among all inputs), Secure / Alarm as expected; (9) pulse a relay that is a control point → 7:4 / 7:3 rows with source type 8 named after that relay; does a door's strike relay (driven by its ACR, no 114) also report? | NERA on receipt |
| 23 | **Transaction recovery and retention** (open, step 9a part 1): (a) SDK §11.2 / §11.8 — 303 can restart reporting from a given transaction index; is that index the transaction serial? Until known the Gateway keeps 303 −2 (the *Serial gap* check was removed with the activity log on 2026-12-18); decide after item 22 (6). (b) Retention / purge rule for stored transactions: decide when step 9 stores them again | Bench; retention: us |
| 17 | Bench-confirm **mixed mode** (low risk — SDK §5.3.2 shows both channel types in one driver): one IP Client and one IP Server X1100 on the same Gateway at the same time, both accepted and reporting events; a pending controller receives an ID from the cmd 19 range. Since step 4e also: the IP Server checks in `docs/plans/step-4e-ip-server-connections.md` §4 (pre-connect 1107 answer while offline, redial after unplug, readdress / delete while running, SCP number free for IP Client after 015, serial mismatch), and *Connect IP Server controller*: the ID report arrives without a pre-connect 1107 / 1105 and the controller is released afterwards. Seen 2026-12-15 with driver 4.7.1.41: the pre-connect 1107 / 1105 of an IP Server record are not queued while it is offline (post error 2); they are sent again after the ID report | NERA on receipt |
| 19 | **Which controller model arrives: X1100 or X1100C** (added 2026-12-02). The POC targets the X1100 (internal SIO model **196**, hardware ID 217, product/device ID 3; `HardwareCatalog`). The **X1100C** (install guide PLT-08293 A.4, Aug 2026) has the same I/O and capacity (4 readers, 7 inputs, 4 relays; 64 readers / 615 inputs / 388 outputs; 32 IO modules) and the same DIP switches 1–3, plus **DIP 4 ON = "reports and functions like an X1100"** for host software not updated for the X1100C line. HID's documents disagree on its identity: the Getting Started guide's real ID report shows an X1100C as device ID **4**, hardware ID **109** (AES132 crypto), whereas SDK PLT-04238 B.5 does not list hardware ID 109 and gives product ID 4 to the **X1050C** (§11.25; internal SIO model 197). On receipt: (a) note the model on the label; (b) for an X1100C, first try **DIP 4 ON** (X1100 mode) so the POC's model 196 assumptions hold; (c) record the first ID report (device ID, hardware ID, firmware) with DIP 4 OFF and ON, and the model the internal SIO reports in its 404 status, and whether 109 with model 196 is accepted; (d) decide whether to support native X1100C mode (catalog entry + ID mapping) or require DIP 4. Do not assume device 3 / hardware 217 in code. Also not in scope: **X1050C** (single door, 1 reader port / 2 inputs / 2 relays, PoE, no IO module ports; "contact HID sales for availability") | NERA on receipt; decision (d): us |
| 27 | **SACA isolation** (2026-12-15): SACA "could be isolated" — its own installation (database and Gateway), or an organization in the shared one? If shared, its card numbers must not repeat SANS or NERA numbers (§3.8 rule 9). Does not block L1–L4 for SANS and NERA | User / SACA |
| 28 | **SMS access levels:** final names, number and review periods (§3.8 rule 3). General and Restricted until then | SANS |
| 29 | **Existing entrances at the first site** (doors, gates, turnstiles), and turnstile model and wiring — later stage | SANS |
| 30 | Is a **reader-only point** needed (attendance, guard tour, assembly point)? Recommendation: not now | User / SANS |
| 31 | Bench-verify: (a) an ACR without reader and lock as an emergency exit; (b) 124 date range on a level; (c) 1220 exception, and whether it survives a new 8304 for the same card | NERA |
| 32 | **Meaning of *access group*** in the AAMS requirement document, which names it without defining it. Assumed: several access levels given by job role (§3.8 rule 7) | SANS |
| 33 | **Anti-passback** (later stage): the AAMS document sets soft / hard per reader group, but HID sets it per reader (115 `apb_mode`). Which mode applies when a reader is in two groups with different modes? It also works only within one controller | SANS; design: us |
| 34 | Bench-verify **memory**: `ram_size` / `ram_free` in the ID report of our X1100 with `nAlvl` 5,000 and 100,000 cards, before rollout (§6.3) | NERA on receipt |
| 36 | **Installed controller and reader models** (2026-12-16): the AAMS document requires the *existing* HID controllers to be connected, "for each controller model". **Answered by the user 2026-12-16: we support the X1100 and the X1100C.** Still open: how many of each are installed, the reader models, and confirmation from SANS that no other controller model is in use (`docs/plans/aams-requirement-check.md` §4) | SANS |
| 37 | **First card unlock, LED / advanced control, guard-tour checkpoints, meaning of *time zone* in a schedule** (same file, §3–§4) | SANS; design: us |
| 38 | **PIN length and duress PIN** (2026-12-17): how many digits (default 4; fixed per controller at creation, §6.3), and what a duress PIN must do. HID accepts a duress PIN at *card and PIN* access points without any setting: the PIN with its last digit one higher, 9 becomes 0 (SDK §8.1.4) | SANS (S30, S31) |
| 39 | **Restart only the driver inside the Gateway** (2026-12-18): can 203 be followed by 11 / 19 / 12 again in the same process (no service restart), and do IP Client and IP Server controllers reconnect after it? HID does not say whether 11 can be sent again after 203. Until verified, saved driver settings (§5.3) apply only by a manual Gateway service restart | Bench: us |
| 35 | **AAMS document, delivery schedule:** Requirements (31 Dec 2026) end after Development (17 Aug 2026) and UAT (30 Sep 2026); correct before it is final | SANS |
| 40 | **How IDCube configured the existing controllers** (2026-12-22): the 8-groups-per-card limit is a per-card limit, so it comes from 1105 `nAlvl` = 8, from 1107 `oper_type` 1 with 4 operating modes (SDK §10.4: the 32 card slots split 4 × 8), or from IDCube's software only. 1853 gives counts and the card record size only. **Update 2026-12-23 (bench):** command **1703** (read access database specification; in HID's .NET wrapper, not in the SDK PDF) is answered before any 1107 / 1105 and returns the controller's own 1105 (all zeros on the factory-new X1100A), so 1105 `nAlvl`, PIN digits and card number size can be read from a used controller without changing it; to confirm on a configured controller. 1107 `oper_type` / `nOperModes` still have no read command. A 1105 that differs from the controller's makes every 8304 fail (SDK §10.3.1). Needed: IDCube's 1107 (`nAlvl`, `oper_type`, `nOperModes`) and 1105 (`nAlvl`, PIN digits, card number size) values. Whatever the answer, our 1107 / 1105 need a re-initialization (§3.7 rule 4a), which erases IDCube's cards on that controller | SANS (S34), via the IDCube supplier |

---

## 13. Reference index

| Topic | File |
|---|---|
| System overview | `HID Doc/Extracted/Docs/Docs/Aero_Getting_Started_Guide_v1_2/01 Intro.md` |
| Driver usage, message loop | `…/02 Using the driver.md` |
| IP Server / IP Client connection | `…/03 Establishing Connection.md` |
| Hardware init sequence + test logs | `…/04 Initializing the hardware.md` |
| Formats, holidays, TZ, access levels, cards | `…/05 Access Control Configuration.md` |
| Full command & transaction reference (NDA) | `HID Doc/Extracted/Docs/Docs/PLT-04238_SDK-Specification.pdf` — §5.9–5.17 startup, §6.7 cmd 112, §8.2 cmd 115, §10 cardholder DB, §11.10 transactions |
| X1100 wiring / DIP / LEDs | `HID Doc/Extracted/Docs/Docs/Installation-Guides/PLT-04233…X1100…pdf`, `PLT-08293…X1100C…pdf` |
| C# sample (structure-based) | `HID Doc/Extracted/Code Samples/Code Samples/hidaerosamplecs_1_0_0_2/` |
| C# sample (console, OSDP reader) | `HID Doc/Extracted/Code Samples/Code Samples/aerochat1_4_15/` (`OsdpReader.cs`, `Description.cs`, `StatusResponses.cs`) |
| Product requirements (AAMS Phase 1, near-final draft; base reference) | `HID Doc/Extracted/AAMS_Development_Requirement_Specification_Phase1.docx` |
| Locations, access points, access levels | `docs/plans/location-structure-and-access-points.md` |
| Check of the AAMS requirement document | `docs/plans/aams-requirement-check.md` |
| Workshop decisions | `HID Doc/Extracted/MoM_Access_Visitor_Workshop_2026-11-12.docx`, `MoM_Attendance_Workshop_2026-11-11.docx` |
| House code style | `.claude/skills/code-style/SKILL.md` |
| SDK DLLs used by the build | `AccessControll_App_poc/lib/HIDAero/<sdk-version>/` |
| Engineering standards (planning / implementation / review baseline) | `dotnet10-engineering-standards/` (CORE, FEATURE-PATTERN, README) |
| .NET 10 compatibility probe | `tools/AeroSdkCompat/` |
