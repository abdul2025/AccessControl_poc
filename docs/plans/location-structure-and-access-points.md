# Location structure and access points — plan

| | |
|---|---|
| **Date** | 2026-12-15, last updated 2026-12-16 (structure as built in L1, §2.2) |
| **Status** | **Structure approved 2026-12-15**, including the review in §10. **Access model approved 2026-12-16** (§5: reader groups, schedules, access levels and access groups replace the earlier "access rule"). Binding summary: `PROJECT_SPEC.md` §3.8. **L1 and L2a built 2026-12-16**; L2b, L3 and L4 not started |
| **Replaces** | The *Building / Floor / Area* suggestion in [`real-building-example.md`](real-building-example.md) §9; parts of [`step-5-8-card-thin-slice.md`](step-5-8-card-thin-slice.md) (see §8) |
| **Sources** | **AAMS Development Requirement Specification, Phase 1** (near-final draft; a base reference since 2026-12-16; called *the requirement document* below); workshop minutes 11 and 12 Nov 2026; HID SDK specification PLT-04238 (section numbers only — HID confidential); product overview PLT-04237; VL70LF guide PLT-07752; HID sample files 10, 11 and 15; our spec, plans and code |

## 1. The result in short

1. **The structure is Organization › City › Site › Building › Area › Room** (user, 2026-12-16). The application always
   shows this order. City groups the sites; it is a shared list that each site chooses from, not a record of its own in
   the tree (§2).
2. **Doors are not the last level of that chain.** An access point connects two places, so it is linked to the places
   instead of sitting under a room. A main entrance leads into a *building*, a gate into a *site*, and a corridor door
   into an *area*. None of them belongs to a room.

```
PLACES                              ACCESS POINTS (doors, gates, turnstiles …)
Organization                        From  ──►  Leads to        + entry reader, exit reader (optional)
 └ (City) Site                      Outside ─► Site            perimeter gate
    ├ Building                      Site ────► Building        main entrance
    │   ├ Area                      Building ► Area            corridor door, floor door
    │   │   └ Room                  Area ────► Room            office, server room
    │   └ Room                      Room ────► Room            inner vault
    └ Area (outdoor)                Site ────► Area            fenced yard, parking
```

HID uses the same idea: for anti-passback each reader has the area a person must be in and the area they move to
(SDK §8.1.8, §8.2). "From" and "Leads to" give us both values if we need that feature later.

## 2. Places (shown as "Locations" in the application)

In this plan, *place* means any site, building, area or room. The screens say *location*.

| Level | Meaning | Parent | Required? | Main fields |
|---|---|---|---|---|
| **Organization** | SANS, SACA, NERA | — | yes | code, name |
| **City** | Where a site is: Jeddah, Riyadh. Groups and filters sites | none: one list for all organizations | yes, on every site | code, name |
| **Site** | A location with its own address: HQ, an airport | Organization | yes | code, name, **city**, owners |
| **Building** | One building | Site | no | code, name, owners |
| **Area** | A floor, wing or department; outdoors, a yard or parking | Building, Site **or another area** (one level deep) | no | code, name, security level, owners |
| **Room** | One room: office, server room, control room | Area **or** Building | no | code, name, security level, owners |

Rules:

- **Levels can be skipped, never reordered.** A small site does not need invented areas, and a fenced yard does not
  need a building.
- **City is a managed list that each site chooses from** (2026-12-16; was free text). It is not a level of the tree,
  because Jeddah would be repeated for every organization, and the requirement document gives nothing to a city: owners,
  rights and filters are by site, building and area. A city has no owners, doors or access of its own. Access to all
  sites of a city is given by an access level that combines their reader groups (§5). If SANS has city or regional
  managers, the list is extended (§9 item 15).
- **Floor is a kind of area**, not a level. An area may contain areas, one level deep: *Floor 2 → East wing → Room*. A
  reader group can then use the whole floor or one wing.
- **A code and a name are unique inside the parent**, so every building can have a `GF`. Site codes are unique inside
  their organization, so SANS and NERA can both have an `HQ`. Outside the Locations pages a site is therefore written
  with its organization and city: `SANS / Jeddah / HQ`.
- **Level and parent are fixed when a place is created.** To move one, create it in the new position and delete the old
  one.
- **A door or gate is not an area.** An area is a space people are in. "Main gate" and "Front door" are access points
  (§3). A lobby or a yard is an area. Example: *Main HQ Gate* is an access point
  from Outside that leads to the site HQ; *Building One front door* leads from HQ to Building One.
- **Every new area needs a security level, and so does a room directly in a building**; there is no silent default (see §5 rule 6). Only a room inside an area may be left empty: it then follows its area, and the screens say so.
- **A code of an organization or location has no hyphen**, because hyphens separate the codes in generated access point names
  (2026-12-17).
- **Security levels are a list users manage** (§2.1), not fixed in code.
- **Security level and owners belong to the place**, not the door. The minutes speak of an *area owner* who reviews
  access and approves visits. This changes the earlier suggestion of a
  security level on each door.
- **A site, building, area or room can have one or more area owners** (requirement document; 2026-12-16).
- A place cannot be deleted while it has places inside it or controllers, boards or access points that use it. An organization or city with sites cannot be deleted.

### 2.1 Security levels (decided 2026-12-15: flexible setup)

SMS is the binding reference, but its final values are not known. The levels are therefore data, managed on a page:

| Field | General (start value) | Restricted (start value) | Purpose |
|---|---|---|---|
| Name, code | General, GEN | Restricted, RES | renamed to the SMS names later |
| Rank | 1 | 2 | order, lowest to highest; used by "up to a chosen level" (§5) |
| Review every … months | 12 | empty | access review by the owner; empty = not set yet |
| Owner must approve | no | yes | access requests and visits, when those features exist |

Levels can be added, renamed and reordered without a code change. A level in use cannot be deleted. Places and reader
groups point to the level itself, so renaming one changes nothing else. A **security level** describes a place; an
**access level** (§5) describes who may enter and when. The screens must keep the two apart. General's 12 months assumes it matches the minutes'
"Level 1 every 12 months"; SANS confirms.

### 2.2 As built in L1 (2026-12-16)

| Screen | Contains |
|---|---|
| Main menu **Organizations** | tabs *Organizations*, *Locations*, *Security levels* |
| Organizations | list, with a link to each organization's sites |
| Locations | organization › city › a card per site with its buildings, areas and rooms as a tree; filters by organization and city; a search over all levels. **Manage cities** opens the city list |
| Location details | path, main facts, everything inside, controllers, record history |
| Security levels | list in order; *Higher* and *Lower* change the order |
| Controller form | site, and *Installed in* (only places of that site) |

| Data | Contains |
|---|---|
| `Organizations`, `Cities`, `SecurityLevels` | one table each |
| `Locations` | site, building, area and room: level, parent, site, code, name; a site also has its organization and city |
| `Scps` | site (required) and `InstalledInId` (optional) |

Migrations: `AddLocationStructure` (the old sites became locations and kept their IDs) and `AddCities` (typed city names
became the list). These pages have their own permission, `LocationConfiguration`, which allows everyone until sign-in
exists.

## 3. Access points

| Field | Values | Note |
|---|---|---|
| **Leads to** | a site, building, area or room | required; decides which place-based reader groups include it |
| **From** | a place, or Outside | a choice is required; needed for the route check (§5) |
| **Type** (exists) | Door, Gate, Turnstile | the physical equipment. *Barrier* exists in the code but is out of scope |
| **Purpose** (new) | Main entrance, Secondary entrance, Internal door, Room door, Emergency exit | shown in lists now; filters and reports later. Never changes how the door works |
| **Counts for attendance** (new) | yes / no | which in/out readers feed attendance |

- **Entry reader** = going *From → Leads to*. **Exit reader** = the opposite direction, with one of two meanings:
  - **Leaving** (default): anyone allowed in may go out.
  - **Entering the other place**: for a door between two controlled places, such as HR and Finance. Each reader then
    needs access to the place it leads into.
- The places of an access point must be in the **same site as its controller**. Different buildings are allowed.
- Each reader uses one of the controller's 64 (ACRs), so 32 access points with both readers.

### Coverage of entrance types

| # | Entrance | HID | Our software today | Work needed |
|---|---|---|---|---|
| 1 | Door: entry reader + exit button | yes | ✅ | — |
| 2 | Door: entry + exit reader (main entrance, attendance, server room) | yes, paired readers §8.1.3 | ✅ | — |
| 3 | Room with several doors | yes | ✅ | each door leads to the same room |
| 4 | Pedestrian or perimeter gate, roller shutter | yes | ✅ as Gate | — |
| 6 | Entrance open to everyone in working hours | yes, sample file 15 | ❌ | a schedule that unlocks the access point, with step 6 |
| 7 | **Turnstile** | yes, its own reader setting (§8.2) | ⚠️ handled as a normal door | send HID's turnstile setting. Without it, people queuing may not each get a release. **Later**, when model and wiring are known |
| 8 | **Emergency exit, no reader** (alarm only) | yes, an access point may have no reader (§8.1) | ❌ a reader and lock are required | allow no reader and no lock |
| 9 | **Reader only**, no lock (see below) | lock link is optional (§8.2) | ❌ a lock is required | allow no lock. **Open** (§9 item 7) |
| 10 | Two-door airlock | yes (§8.3, sample file 10) | ❌ | later; both doors must be on one controller |

**Excluded (decided 2026-12-15):** elevators, vehicle barriers, outdoor readers.

**What a reader-only point is for.** A reader on a wall that opens nothing; it only records *who was here, and when*:
an attendance reader where there is no controlled door, a checkpoint on a guard's round, or an assembly point where
people badge during an evacuation. It is **not needed for attendance at a door that already has entry and exit
readers**. Guard tours appear in the minutes only as a report. Recommendation: leave it out until SANS asks for one.

**Correction to our spec and code:** `AccessPointType` and spec §3.4 say the type never changes a command because HID
has no field for it. That is wrong for turnstiles. Once row 7 is built, the type is part of the published configuration.

A turnstile with readers in both directions needs checking: HID's setting is *either* turnstile *or* paired reader, so
it is probably two readers with one release relay each (inference — confirm with the turnstile's wiring).

**Safety:** emergency exits and fire release must work by hardware, never by card, software or network.

### 3.1 As built in L2a (2026-12-16)

- **Form** (controller → Hardware → Access points): *From* (a location or Outside), *Leads to*, *Purpose* and *Counts for
  attendance*; with an exit reader also what a badge there means. *From*, *Leads to* and *Purpose* must be chosen.
- **Both locations are in the controller's site**, and they differ. *Entering the other location* is refused when *From*
  is Outside. A controller's site cannot change while it has access points, or boards with an *installed in* location.
- **Generated name** = organization, site … location it leads to, then `IN` or `OUT`: `SANS-HQ-B1-IN`. The second access
  point into the same location gets a number: `SANS-HQ-B1-2-IN` (user, 2026-12-16). The number stays while the access point
  leads to the same location; the lowest free number is used for a new one. A number that is also the code of a location
  directly inside is skipped, and such a code is refused when an access point already has the number. The name is worked out from the codes, so it changes when a code changes.
- **Shown** in the form, on the access point and reader cards, on the location page, in *Card reads* and in *Activity*.
  *Activity* leaves it out when the number belonged to another access point at that time.
- **External boards** have an optional *installed in*; the built-in board is where the controller is.
- **A location cannot be deleted** while an access point leads to or from it, or a board is installed in it. Changes that use
  a location and changes that delete one run one at a time (`ILocationUsageLock`), so this also holds when two people save at
  the same moment.
- **Card reads and Activity** show the access point that had the number when the event was received. The generated name beside
  it is today's.
- Migration `AddAccessPointLocations`: existing access points lead to their site from outside, as internal doors, until
  edited. Location data is not part of a published version, so controllers show no unpublished changes because of it.

## 4. Where controllers fit


A controller is equipment, not a level. It has a **site** (required) and an optional **installed in** place, such as
"Building A, comms room", so a technician can find it. That place has **no effect on access**: one controller may serve
several floors or buildings, and one building may need several controllers. An external board (X100, X200, X300) has its own optional *installed in* (L2a).

## 5. Access model: reader groups, schedules, access levels, access groups

Approved 2026-12-16. It follows the requirement document (*Reader groups*, *Access levels*, *Access schedules*) and
replaces the single "access rule" of the first draft. Administrators create all four, as many of each as needed:

| Part | Contains | Example | In HID? |
|---|---|---|---|
| **Reader group** | name, site, description, access points | HQ – Server rooms | no, only in our software |
| **Schedule** | days, hours, holidays; enabled or disabled | Sun–Thu 07:00–17:00 | yes, time zone |
| **Access level** | one or more reader groups + **one** schedule | HQ Staff – working hours | yes, access level |
| **Access group** | several access levels, given to people by job role and site | HQ IT | no, only in our software |

- A single access level can also be given **directly to a person**, for exceptions and approved requests.
- Groups are not nested, so "why can this person open this door?" keeps a short answer.
- A reader group belongs to one site. **An access level may combine reader groups of different sites; only a central
  administrator can create or change such a level.**
- Reader groups and access levels keep a **history of who changed them and when**. A reader group shows the access
  levels that use it.
- Each assignment to a person records its **validity dates** and **how it was granted**: role, request or temporary.
- Administrators never see HID level numbers (§5.1).
- The pages have their own permission from the start. Today every policy allows everyone, so **sign-in and
  administrator rights by site are needed before real use**.

The document does not define *access group*; the meaning above is our reading (§9 item 10).

The access points of a reader group are a list of one or more of:

| Choice | Includes |
|---|---|
| Entrances of a place | only the access points that lead to that place |
| A place and everything inside it | the above, plus every place below it **up to a chosen security level** |
| Single access points | exactly those |

Rules:

1. **Nothing opens by default.** Belonging to a place or organization gives no access.
2. **Restricted places are never included silently.** "Building A and everything inside" covers General places;
   Restricted ones must be chosen.
3. **Route check.** Access to the server room is useless without the main entrance. The software warns, using
   From / Leads to, and does not add access by itself.
4. **The exit reader is included and always open** to people with the access level, whatever the entry schedule.
   Otherwise staff with a 07:00–17:00 level could not badge out at 17:05. A different exit schedule is a deliberate
   choice with a warning. An exit reader set to *Entering the other place* is not included; it follows the levels for
   that place.
5. **Personal exceptions** (allow or block one access point) override access levels, with a reason and an end date. A
   block covers the entry reader only, unless the exit is chosen too.
6. **Preview before saving.** Adding a door, moving it, or changing a security level, reader group or access level can
   open doors to existing people, so the software first shows which levels and groups and how many people gain or lose
   access.
7. **At most 32 access levels per card on each controller** (HID maximum), counting access groups, direct assignments
   and dated levels. The software refuses the 33rd with a clear message.
8. **Temporary access.** Visitors and contractors use the **card's own start and end dates**. Employees, whose card must
   keep working, get a **dated level**; people with the same access level and the same period share one, because the
   dates belong to the HID level and every different period uses another level number.

The Gateway turns access levels into HID access levels per controller. Places themselves are never sent to a controller. Moving
an access point to another place can change who may open it, so affected controllers show unpublished changes.

### 5.1 How permissions reach the controllers

The Web only saves what is wanted. The **one Gateway** owns the HID driver and is connected to every controller. Each
SDK command carries the controller's SCP number, so one Gateway addresses them all. The controller makes the decision
at the door and keeps working when the Gateway is offline.

| Our data | SDK command | Sent to | Sent when |
|---|---|---|---|
| Holidays, Ramadan | **1104** | controllers that need them | list changes |
| Schedule | **3103** time zone (1 = Always) | controllers using it | schedule changes |
| Access level (with its reader groups) | **2116** access level: one time zone per reader, 0 = no access | controllers with a door in the level | level, reader group, door or place changes |
| Dated level for employees (§5 rule 8) | **2116 + 124** (date range on the level) | same | created / removed |
| Person's card | **8304** (5304 on older firmware): card number, active, start / end, up to 32 level numbers | controllers where the person has at least one door | card, access group or direct level changes |
| Personal exception | **1220** per card: reader + time zone, 0 = blocked | controllers of those doors | exception changes |
| Card removed | **3305** | controllers that hold it | person leaves, or loses all access there |

**Order:** giving access sends schedules, then levels, then cards. Removing access sends cards first, then levels. Each
command is done only when the controller answers OK; a refusal or an offline controller stays *pending* and is shown.

**Example** (§6; controllers 11 and 12 of `real-building-example.md`). Time zone 1 = Always, 2 = Sun–Thu 07:00–17:00.

| Level | Reader (ACR) → time zone | Meaning |
|---|---|---|
| SCP 11 level 1 | 0 → 2, 2 → 2, 3 → 1 | main entrance in, corridor; main entrance out always |
| SCP 11 level 2 | 1 → 1, 4 → 1 | server room in and out, always |
| SCP 12 level 1 | 0 → 2 | HR office |

| Card | SCP 11 | SCP 12 |
|---|---|---|
| Ahmed (HQ Staff) | level 1 | level 1 |
| Sara (HQ IT) | levels 1, 2 | level 1 |

Moving Ahmed to HQ IT is **one 8304 to SCP 11**. No other controller or card is touched.

**A person's access is the sum of their levels.** Level numbers belong to one controller: level 1 on SCP 11 and
level 1 on SCP 12 are different things. An access group has no number: the card carries the levels inside it.

### 5.2 Level limits and controller memory

| | Per card, on each controller | Per controller |
|---|---|---|
| HID maximum | 32 | 32,000 |
| Configured today | 32 | 255 |
| **Decided 2026-12-16** | 32 | **5,000**, set before rollout: a later change needs a controller reset (spec §3.7 rule 4a) |

The memory for the card database is **16 MB** (16,777,216 bytes, `ram_size` in HID's sample ID reports for an X1100A and
an X1100C). Those samples reserve 100,000 cards and use 112 bytes per card. With our card layout:

| Levels per controller | Card record (HID formula) | Estimated use per card | 100,000 cards | Left free |
|---|---|---|---|---|
| 255 | 76 bytes | 84 bytes | 8.4 MB | 8.4 MB |
| **5,000** | 108 bytes | 116 bytes | 11.6 MB | 5.2 MB, less about 0.3–0.6 MB for the levels themselves |

The 8 bytes between record and use are **our estimate** from the samples, not documented by HID; check them on the bench
(§9 item 12). The 0.3–0.6 MB is also our estimate (1–2 bytes per reader, 64 readers per level); date ranges may add more.
HID publishes no size for levels. Numbers of ended dated levels are reused. Schedules and the event log also use memory. The controller reports total and free memory in every
ID report, so the **controller page will show both**.

## 6. Example — HQ, Building A

| Access point | From | Leads to | Purpose | Readers |
|---|---|---|---|---|
| Perimeter gate | Outside | Site HQ | Secondary entrance | in |
| Main entrance | Site HQ | Building A | Main entrance, attendance | in + out |
| Lobby corridor door | Building A | Area Ground floor | Internal door | in |
| Server room door | Area Ground floor | Room Server room *(Restricted)* | Room door | in + out |
| HR office door | Area Floor 1 | Room HR office | Room door | in |
| East stair exit | Building A | Site HQ | Emergency exit | none |

| Reader group | Access points |
|---|---|
| HQ – Building A general | Building A and everything inside, up to General |
| HQ – Server rooms | entrances of Server room |

| Access level | Reader groups | Schedule |
|---|---|---|
| Building A – working hours | HQ – Building A general | Sun–Thu 07:00–17:00 |
| Server rooms – always | HQ – Server rooms | Always |

| Access group | Access levels | Result |
|---|---|---|
| HQ Staff | Building A – working hours | main entrance, corridor and HR office. Not the server room |
| HQ IT | Building A – working hours + Server rooms – always | also the server room |

If HR should be closed to other staff, its room is set to Restricted. The perimeter gate leads to the *site*, so it needs
its own place in a reader group.

**Names are generated** from the codes, as the minutes ask: `SANS-HQ-A-GF-SRV-IN`,
`SANS-HQ-A-GF-SRV-OUT`. They start with the organization code (user, 2026-12-16), because two organizations can use the
same site code.

## 7. Check against the workshop minutes

| Requirement | Covered by |
|---|---|
| Hierarchical sites and one central view | §2, built (§2.2) |
| Who can open which door | reader groups point to places and access points (§5) |
| SMS access levels are the binding reference | security level on areas and rooms; values come from SMS |
| Review by the area owner, approval for restricted areas | owner and security level (§2) |
| Default access by job family and location | access groups + places |
| Visitor access groups by location | same access levels; the visitor's card has the start and end dates |
| More than 8 groups per card | up to 32 HID levels per card **on each controller** |
| Standard reader names | §6 |
| Held-open alert, 5–10 minutes | already set per access point |
| Who is on site | entry and exit readers on site and building entrances; not reliable where the exit has only a button |
| Attendance from in/out readers | *Counts for attendance* |
| Guard tours | open: reader-only point (§3, row 9) |
| SANS first, then SACA and NERA | Organization |

### 7.1 Check against the requirement document (access levels and permissions only)

| Requirement | Covered by |
|---|---|
| Reader groups: name, site, description, levels using it, history | §5 |
| Access levels: one or more reader groups + a schedule | §5 |
| Schedules by time, day and holiday; enabled or disabled | §5, §5.1 |
| Area owners: one or more per site, building or access area | §2 |
| Employee profile: groups, levels, validity, how granted | §5 assignments |
| Default access by job role and site | access groups (§5) |
| Temporary access for visitors, contractors and employees | §5 rule 8 |
| Administrators limited by role and site | own permission now; sign-in and site rights before real use (§5) |
| Anti-passback per reader group, soft or hard | **later stage** (§8) |
| Access requests, approvals, delegation, periodic reviews | **later stage** (§8) |

The rest of the document was checked on 2026-12-16: [`aams-requirement-check.md`](aams-requirement-check.md). Nothing in it changes the place structure. Its sectors, directorates, departments and units describe people, not places; they come with L4.

## 8. How it will be built

**Data:** `Organizations` and `Cities`, plus **one `Locations` table** for Site, Building, Area and Room (level, parent, code, name).
Users see fixed levels, while access points and reader groups need only one link to "a place". Separate tables would need four
links each time. A further level later, such as Campus, becomes a small change.

| Stage | Delivers |
|---|---|
| **L1 Locations** ✅ 2026-12-16 | As built: §2.2. Organizations; the place tree; city list; security level list; the existing site moves in and keeps its ID; controllers get *installed in*. The **owners are added in L4**, because they are people |
| **L2a Access points between locations** ✅ 2026-12-16 | As built: §3.1. Leads to / From, purpose, meaning of the exit reader, attendance flag, generated names, *installed in* for external boards, delete check. Database and screens only; nothing sent to a controller changes |
| **L2b Door settings** (next) | Emergency exit without a reader; and from the requirement check ([`aams-requirement-check.md`](aams-requirement-check.md) §5): grant time up to 254 s, strike mode, reader enabled, extended access time. These change command 115, so controllers will show unpublished changes |
| **L3 Access levels** | Reader groups, schedules, holidays and Ramadan, access levels, change history, own permission for these pages, per-controller level numbers, 5,000 levels per controller, route check, preview |
| **L4 Cardholders** | People with an organization, job role and work place; cards, access groups, assignments (groups and direct levels, validity, how granted), 32-level check, dated levels, exceptions, area owners, pending state per controller; departments and units, extended-time mark, one active card |
| **Small extra** (any time) | Total and free controller memory on the controller page (§5.2) |

### 8.1 Where we stopped (2026-12-17)

**Done:** L1 and L2a, built and applied to the development database. The rules were tested through the forms on a database
copy; nothing was tested on a real X1100, because the sandbox controller has not been received (2026-12-17). Reviewed on
2026-12-17 against this plan: repeated generated names, deleting a location while it starts being used, and old card reads
shown with a newer access point were fixed.

**Sign-in** is left for a later stage (user, 2026-12-17). Until then everyone who can open the application can change
everything; it is required before real use.

**Next: L2b.** It changes command 115, so controllers will show unpublished changes. Not started; to do:

| Item | Notes |
|---|---|
| Emergency exit without reader and lock | Entry reader and lock relay are required today in the entity, DTOs, form, database, snapshot, compiler, workspace and standard layout. "Not used" is −1 in 115 (SDK §8.2). *Purpose = Emergency exit* is only a label; decide whether the form should tie the two together |
| Unlock time, maximum 254 s | Today `Door.MaxStrikeSeconds` = 255 |
| Strike mode | Fixed today: relock when the door opens. Offer also: relock when it closes. HID advises against the mode without either |
| Extended access time | 115 `strk_t2` and `dc_held2` (2-second units), 0 today. Takes effect only for cards with the extended-time mark (L4) |
| Reader enabled | How a disabled reader is sent is not decided |
| Snapshots | New fields must be left out of the JSON at their default values, as `ExitAccessMode` is, so that old versions keep their hash |

**Then:** L3 access levels, L4 cardholders.

**PIN points for L4** (2026-12-17):

- The PIN goes to the controller in the card record (8304). Until L4 no person has a PIN there, so keep access points on *Card only*.
- A PIN may not be longer than the PIN length of every controller the person's card is sent to (spec §6.3).
- HID has a *PIN exempt* flag for one person at *card and PIN* access points; offer it only if SANS needs it.
- Duress: PIN with the last digit one higher. Events must show it clearly; what else happens is SANS question S31.
- Treat PINs as secrets: never in logs, command texts or exports.

**Unique card numbers for L4** (decided 2026-12-17):

- The controller finds a card by its number only; the facility code is not part of the card record. Two cards with the same
  number would share one set of permissions.
- **Rule:** the *final* card number (the number read from the card plus the format's offset, as sent in 8304) is unique in the
  whole system, across all organizations and controllers. The software refuses a repeated number and shows who has the card.
  A unique index in the database enforces it too.
- A blocked, lost or expired card keeps its number. The number is free again only after the card is removed from every controller.
- Existing cards that repeat a number: with different facility codes, one format per facility code, each with its own offset
  (each uses one of the 8 format places). With the same format and facility code, one card must be replaced.
- Changing a format's offset changes the final number of its cards, so it must be refused while cards use that format.
- New cards: one rule for all organizations (a number range for each, or a format whose numbers HID manages). SANS questions
  S4, S32, S33 and S13.
- Before loading real cards, review H10304, which accepts any facility code today.


**Decisions waiting:**

- L3: may an access level have a maximum number of people, so the Director Office takes only one? Recommended: yes (§10 case 12).
- Main HQ Gate, about 500 m from Building One: its own X1100 at the gate (recommended) or an X100 board over RS-485. The
  user left this open.
- Is there a real guard building at the gate? If so, add it as a building under HQ.

**Data:** Building One has its front and rear door (Parking → Building One), published as version 2 and not applied yet. Main
HQ Gate (Outside → HQ) is still to enter.

Changes to `step-5-8-card-thin-slice.md` in L3: level numbers are allocated **per controller** (that plan numbers them
1–254 for the whole system), and levels come from reader groups, not from doors picked one by one for each level.

**Later stages, required by the requirement document:** sign-in and administrator rights by role and site (before real
use), access requests and approvals, periodic access reviews, anti-passback, visitor management. Anti-passback needs its
own design: the document sets it per reader group, HID sets it per reader, so a reader in two groups could get two
different modes (§9 item 11), and it works only within one controller.

**Not in this plan:** airlocks, elevators, vehicle barriers, outdoor readers.

**HID limits to respect:** 64 readers per controller; 32 levels per card per controller; 127 anti-passback areas per
controller, so those numbers would be allocated per controller. Anti-passback and airlocks work only within one
controller.

## 9. Open points and answers

| # | Question | Who | State |
|---|---|---|---|
| 1 | Approve access points linked to places instead of under Room | User | ✅ **Approved 2026-12-15** |
| 2 | SMS access levels | SANS | ✅ Flexible setup (§2.1), starting with General and Restricted; SANS gives the final values |
| 3 | List of existing doors, gates and turnstiles at the first site | SANS | Later stage; does not block |
| 4 | Airport sites: whose doors? | — | ✅ SANS has its own buildings, separate from the airport. Only SANS doors are modelled; an airport location is a normal site |
| 5 | Turnstile model and wiring | SANS | Later stage; turnstile support waits for it |
| 6 | Bench: access point without a reader on a real X1100 (without a lock and in turnstile mode when those are built) | NERA | **Open** — sign-off of L2 |
| 7 | Is a reader-only point needed (§3)? | User / SANS | **Open** — recommendation: not now |
| 8 | Can two organizations have the same card number? | User | ✅ SANS and NERA: no duplicates. **Open:** SACA may be isolated; how is not decided (spec §12 item 27) |
| 9 | Bench: 124 date range on a level, 1220 exception, and whether an exception survives a new 8304 | NERA | **Open** — sign-off of L3 / L4 |
| 10 | Does *access group* in the requirement document mean several access levels given by job role? | SANS | **Open** — we assume yes (§5) |
| 11 | Anti-passback: which mode applies when a reader is in two reader groups with different modes? | SANS | **Open** — for the anti-passback stage |
| 12 | Bench: total and free memory with 5,000 levels and 100,000 cards (§5.2) | NERA | **Open** — before rollout |
| 13 | Can one access level combine reader groups of different sites? | User | ✅ **Approved 2026-12-16** — yes, created by a central administrator only |
| 14 | Requirement document, delivery schedule: Requirements (31 Dec 2026) end after Development (17 Aug) and UAT (30 Sep) | SANS | **Open** — correct before it is final |
| 15 | Are there city or regional managers who own or approve access for a whole city? | SANS | **Open** — the city list is enough until then (§2) |
| 16 | Do generated access point names start with the organization code (`SANS-HQ-A-GF-SRV-IN`)? | User | ✅ **Decided 2026-12-16** — yes (§6) |
| 17 | Which controller models? | User / SANS | ✅ **X1100 and X1100C** (user, 2026-12-16). **Open:** how many of each, the reader models, and the bench check of the X1100C (spec §12 items 19 and 36) |

## 10. Review of 2026-12-15 — cases checked

**Changed in this plan:**

| # | Case | Problem in the first draft | Now |
|---|---|---|---|
| 1 | Staff badge out after their schedule ends | Both readers had the same schedule, so they would be refused at the exit | Exit is always open by default (§5 rule 4) |
| 2 | Door between two departments with a reader on each side | Finance staff could have entered HR through the exit reader | The exit reader has a meaning (§3) |
| 3 | A new door or a changed security level opens to existing groups | Nobody would notice | Security level is required, with a preview (§2, §5 rule 6) |
| 4 | Floor with wings or departments | One area level was not enough for large buildings | One level of area inside area (§2) |
| 5 | Department spread over floors or buildings | One rule had one place | A reader group holds a list of places (§5) |
| 6 | **Same card number in two organizations** | The controller finds a card by number alone, so two people could share one record | Card numbers are unique in one installation; SANS and NERA have no duplicates. If SACA joins the same installation with repeated numbers, the format's number offset (1102) can separate them; §9 item 8 |
| 7 | Temporary extra access on a permanent card | The card's end date ends *all* its access | A dated level (2116 + 124), still enforced offline. HID's "temporary level" is not usable: our card layout (1105) does not reserve it |
| 8 | Area owner in L1 | People do not exist until L4 | Owner added in L4 |
| 9 | City typed as text (2026-12-16) | "Jeddah" and "Jedda" would be two cities in filters and reports | One city list; every site chooses from it (§2) |
| 10 | Two organizations with a site `HQ` (2026-12-16) | Controller pages showed only `HQ` | Organization and city are shown with the site (§2) |
| 11 | Gates and doors entered as areas (2026-12-16) | They would be counted as spaces, and an access point could lead to a door | Rule added (§2) |
| 12 | A room for one person inside a shared area: the director's office inside HR (user, 2026-12-16) | "HR and everything inside, up to Restricted" would also open the office | The room has a higher security level (*Private*, above Restricted). It gets its own reader group (*entrances of Director Office*) and access level, given **directly to that one person** and to no access group. To decide in L3: a maximum number of people on an access level, so a second person is refused and not only noticed |

**Checked, no structural change needed:**

| Case | Answer |
|---|---|
| Ramadan hours | A holiday entry can last up to 128 days and have its own hours in a schedule (1104 / 3103) |
| Shifts over midnight | An interval stays inside one day, so the software writes two |
| SACA or NERA people in a SANS building | Access levels work across organizations; the site's organization does not limit people |
| Door moved or rewired to another controller | The place links stay; levels are rebuilt on both controllers |
| Several routes into a building | The route check needs one working route |
| Card replacement | A new card gets the same groups; the old one is deactivated |
| Person inside when their card expires | The exit reader refuses an expired card too; the exit button or a guard is needed |
| **Access removed while a controller is offline** | The old access keeps working at that controller until it reconnects. The software must show this clearly |
| Gateway stopped | Controllers keep deciding; changes wait. A standby Gateway is a production topic |
| Capacity | One driver handles up to 1,024 controllers (we configure 512); 5,000 levels (§5.2; 255 until that change is built), 255 schedules and 100,000 cards each. Raising our own settings later needs a reset of each controller |
| Lock-down of a building | Possible later with existing commands, because doors know their place |
