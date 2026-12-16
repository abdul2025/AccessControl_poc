# Check of the AAMS requirement document against our spec

| | |
|---|---|
| **Date** | 2026-12-16 |
| **Document** | `HID Doc/Extracted/AAMS_Development_Requirement_Specification_Phase1.docx` (near-final draft, base reference) |
| **Compared with** | `PROJECT_SPEC.md`, `location-structure-and-access-points.md`, and the code after stage L1 |
| **Scope** | The whole document. Its access levels, groups and schedules were checked on 2026-12-15/16 and are in the location plan §5; they are only summarized here |

## 1. Result

1. **Nothing in the document changes the place structure (L1).**
2. **One question can affect the whole project:** the document says the system must connect SANS's *existing* HID
   controllers, "for each controller model". We support the **Aero X1100 and X1100C** (user, 2026-12-16). SANS has not confirmed which
   models are installed (§4, question 1).
3. **Small gaps in the door and reader settings** (§3). They fit into L2 or a small step of their own.
4. Attendance, visitors, approvals, card printing and the integrations are whole modules outside the current POC.

## 2. By section

✅ built · 🟡 planned in L2–L4 · ⬜ no plan yet

| Section of the document | State | Remark |
|---|---|---|
| Sites, locations and buildings | ✅ L1 | |
| Gates, doors and readers linked to a building | 🟡 L2 | *Leads to* / *From* |
| Area owners, one or more per site, building or area | 🟡 L4 | Owners are people |
| Sectors, directorates, departments, units (from iHub) | ⬜ | This structure describes **people**, not places. Keep it apart from the place tree, under the organization; needed with cardholders (L4) |
| Employee profile, job role, access groups with validity and how granted | 🟡 L4 | Data from iHub; the interface is not available yet |
| Several cards, one active, with history | 🟡 L4 | Activating a card must deactivate the previous one on every controller, also those that are offline |
| Card printing, encoding, reprint reason, print log | ⬜ | Own module; printer model unknown |
| HID integration: configuration, events | ✅ | X1100 and X1100C; the X1100C is not bench-tested yet (spec §12 item 19) |
| Reader and door settings | ✅ mostly | §3 |
| Reader health: offline or faulty | ✅ status shown | Alerts to Security: ⬜ |
| Reader online but records no events | ⬜ | Possible from stored events: no read in a period that normally has reads |
| Reader groups, access levels, schedules with holidays | 🟡 L3 | |
| Anti-passback, soft or hard | ⬜ | Spec §12 item 33 |
| Administrator rights by role and site | ⬜ | Needed before real use; sign-in does not exist yet |
| Requests, approvals, delegation, periodic reviews | ⬜ | The review period and owner approval are already fields of the security level |
| New employee, transfer, departure, suspension, acting role, temporary coverage | ⬜ | Built on L4 plus iHub INT-03 |
| Temporary access, automatic end | 🟡 L4 | Dated levels, enforced by the controller also when offline |
| Live events | ✅ card reads, activity | Filter by building needs L2, by reader group L3 |
| Alarm priorities, escalation, recipients; restricted-area alerts | ⬜ | The security level gives *restricted* |
| Guard tours | ⬜ | Required by the document. Existing door readers can be checkpoints; a checkpoint without a door needs a reader-only point (spec §12 item 30) |
| Audit trail of administrative changes | ⬜ partly | Records keep who and when, not the old values |
| Access reports | ⬜ | |
| Attendance | ⬜ | Gate attendance needs the attendance flag and reader direction from L2 |
| Visitors: registration, check-in, block list, overstay | ⬜ | Cards and dates come from L4. An escort rule can be checked by the controller; to be designed |
| iHub, TeamSmart, ELAM | ⬜ | Waiting for interfaces; ELAM is on hold in the document |
| Scale: about 600 readers, 25 branches, 25 readers per controller | ✅ fits | Our limit is 64 readers per controller and 512 controllers |

## 3. Door and reader settings

| Setting in the document | Ours | Gap |
|---|---|---|
| Reader protocol, reader name, reader type (entry / exit) | ✅ | |
| Card In – Card Out | ✅ | Comes from the entry or exit reader |
| Access control, door contact type, REX input | ✅ | |
| Door held time 1–3600 s | ✅ the same range | |
| Grant access time 1–254 s | 1–255 s | We allow one second more: change our maximum to 254 |
| Extended access time 1–255 s | Not built | HID supports a second unlock time, used for marked cards. Needs a door field (L2) and a mark on the person (L4) |
| Door strike mode | Fixed | Show as a setting |
| Offline mode | Fixed: locked, exit button works (decided 2026-12-02) | Keep fixed unless SANS wants it per door |
| Reader enabled | Not built | Add a switch |
| LED mode, advanced control | Fixed | Ask SANS what is really needed |
| First card unlock | Not built | We found no single HID setting for it. Needs a design and a bench test |

## 4. Questions for SANS

| # | Question | Why |
|---|---|---|
| 1 | **Which controller models and reader models are installed today, and how many of each?** Will older controllers be replaced with Aero? | Controllers that are not HID Aero may need a different interface. This could change scope and schedule |
| 2 | Does "25 readers per controller" describe the installed controllers or a design rule? | Sizing |
| 3 | What does *time zone* mean in an access schedule: a named period, or a real time zone? All sites are in Saudi Arabia | L3 |
| 4 | Which LED and advanced control options are used today? | §3 |
| 5 | First card unlock: which doors need it, and does any valid card count? | §3 |
| 6 | Guard tours: are the existing door readers enough as checkpoints? | Reader-only point |
| 7 | Schedule: Requirements end on 31 Dec 2026, after Development (17 Aug) and UAT (30 Sep) | Already spec §12 item 35 |

## 5. What we change in our plan

- **L2** also gets: maximum grant time 254 s, door strike mode, reader enabled, extended access time (the door's value).
- **L4** also gets: departments and units under the organization, the extended-time mark on a person, one active card.
- First card unlock, anti-passback, guard tours and alarms each need their own plan.
