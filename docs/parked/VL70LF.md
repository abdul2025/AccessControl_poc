# Parked: VL70LF reader and face recognition

**Not in this phase** (user, 2026-12-17). Nothing in the active work depends on this page. It keeps what we know, so the
work can be picked up later. Section and item numbers are those of `../PROJECT_SPEC.md` at that date.

**To bring it back:** return §1.3 and build step 12 to scope in the spec, send the questions below, offer the model again for
new readers (`ScpLabels.ReaderModelOptions`), and write the step 12 plan once the REST API documentation is available.

## 1. The reader

| Item | Value | Notes |
|---|---|---|
| Reader | **VL70LF** (model list in the MVC: **VL70LF**, **HID Signo** — `ReaderModel`, 2026-11-26; Signo is the only reader the HID Aero installation guides show, for both OSDP and Wiegand wiring) | **Identified 2026-12-08:** the VL70LF is the **HID Amico 7" biometric face-recognition reader** (part VL70LF-000-0000; 3.5" sibling VL35LF; North American launch July 2026). Not in the HID Aero document set; described by HID user guide **PLT-07752** and the Amico datasheet. Documented: **OSDP v2** on one RS-485 port (shared with the External Access Module) with a setting that allows only a secure OSDP channel, native Wiegand, **power 12 V DC 2 A or PoE 802.3af (802.3at compatible)** — 600 mA @ 12 V idle, 1 A max (HID datasheet PLT-08083, corrected 2026-12-09; the earlier "PoE only" came from the reseller page); not powered from the X1100 reader port, so only RS-485 A/B + ground run to it, never the port's +12 V; one native **10/100 Ethernet** port (REST API, enrolment — not the controller link). Bench: TP-Link TL-PoE160S injector (802.3af/at), laptop → LAN IN, PoE OUT → reader, solid-copper Cat5e/Cat6 T568B (the injector's 28 AWG patch cable only for short runs); use one power source, not adapter and PoE together. Its **own face database** (50,000 faces; 100,000 licensed), a **REST API** offered by HID to partner software, cards (Seos, iCLASS, MIFARE, DESFire, Prox), PIN, QR, HID Mobile Access. The project uses both OSDP and Wiegand readers (§7.1). **Unconfirmed:** that it works with Aero, and what it sends on a face match (§12 items 1, 24). Sources: [PLT-07752 user guide](https://www.assaabloy.com/tw/zh-tw/content-fragments/products/biometric-facial-recognition-readers/hid-amico-biometric-facial-recognition-readers/product-assets/PLT-07752%20A.2%20-%20HID%20Amico%20Biometric%20Readers%20VL35LF%20and%20VL70LF%20User%20Guide.pdf), [datasheet](https://www.assaabloy.com/tw/zh-tw/content-fragments/products/biometric-facial-recognition-readers/hid-amico-biometric-facial-recognition-readers/product-assets/pacs-amico-facial-recognition-reader-ds-en_1.pdf), [launch, SecurityInfoWatch 2026-07-16](https://www.securityinfowatch.com/access-identity/access-control/product/55391362/hid-global-hid-expands-biometric-access-portfolio-with-north-american-launch-of-amico-facial-recognition-readers); power, Ethernet and OSDP v2.2 from the datasheet (read 2026-12-09); capacities from a reseller page ([CSPL](https://csplsoftware.com/hid-amico-technical-specifications.php), lower confidence). |

## 2. Design

### Build step

| # | Step | Delivers | Spec |
|---|---|---|---|
| 12 | **Face enrolment (VL70LF)** — added 2026-12-08, **not started**: needs step 8 (a face is linked to the person's card number) and the answers to §12 items 24–26. Delivers: photo capture / upload with recorded consent, `Infrastructure.Amico` REST client, Gateway sync of people + faces to every VL70LF through the outbox, enrolment status per person and reader, removal on suspend / delete, reader health. The detailed plan (`docs/plans/step-12-face-enrolment-vl70lf.md`) is written once the VL70LF REST API documentation is available — not before | faces recognised at the VL70LF, decided by the X1100 | §7.7 |

### Projects and rules

```
  AccessControl.Infrastructure.Amico/ -> Application, Domain     VL70LF (HID Amico) REST client — planned, step 12; not created yet
```

- **Readers with their own database (VL70LF, step 12):** the Gateway is the only host that talks to them, because it sits on the same network as the controllers and readers. Web writes intent ("enrol face of person X", "remove person X") to the existing `ControllerCommands` outbox, as for controller commands; the Gateway sends it to every VL70LF through `Infrastructure.Amico`. `Application` defines the reader port; it never sees Amico API types.
10. Only `AccessControl.Infrastructure.Amico` calls the VL70LF REST API; only `AccessControl.Gateway` loads it (step 12). Face photos never travel through the controller or the driver.

- A **face** (§7.7) is an extra way to present a person's card, not a separate credential: it is enrolled against the person's card number and is suspended, replaced and deleted together with that card.

### 7.7 Face recognition — VL70LF (step 12, added 2026-12-08)

The X1100 decides only on card numbers; it knows nothing about faces. Intended flow (**inference** from the VL70LF documents — to be confirmed on the bench, §12 item 24):

```
Web ──(cardholder + card number)──► outbox ──► Gateway ──8304──► X1100          (step 8, unchanged)
Web ──(person + face photo + same card number)──► outbox ──► Gateway ──REST──► every VL70LF (own face database)

Face shown ─► VL70LF matches ─► sends that person's card number over OSDP ─► X1100 grants / denies ─► transaction ─► Gateway
```

Rules:

1. **Unchanged:** reader 112 (OSDP), ACR 115, card formats 1102 (the format the VL70LF sends on a match must be defined — §7.4), access levels, cards 8304, transactions. A face match must produce the same 5:x / 6:x transactions as a card.
2. **One card number per person** is the link between our cardholder, the controller's card record and the reader's face record. Enrolling a face needs an active card number (step 8).
3. **Every VL70LF holds every enrolled person** unless §12 item 25 shows a reason to filter by access level; access is still decided by the controller.
4. **Sync, not trust:** the Gateway keeps an enrolment status per person and reader (pending / enrolled / failed / removed) and re-sends after a reader comes back; suspend / delete removes the face from every reader first, then the card.
5. **No new controller commands.** Face data never goes to the controller or the driver (§3.5 rule 10).
6. Biometric handling follows §10.

### Biometric data rules (§10)

- **Biometric data (face recognition, step 12)** — project rules, not legal advice; the legal basis and retention period are §12 item 26:
  - record the person's **consent** (who, when, consent text version) before a face is enrolled; no consent → no face;
  - face photos are kept **only as long as needed** to enrol the readers, encrypted when stored, and deleted after enrolment unless item 26 decides otherwise;
  - only specific roles may capture or view photos; every view, enrolment and deletion is audited;
  - when a person is deleted or leaves, the face is removed from **every** VL70LF and the removal is confirmed per reader;
  - the VL70LF REST credentials are secrets (user-secrets / environment variables), never committed; use HTTPS to the reader where it supports it.

## 3. Bench checks

| # | Check | Expected |
|---|---|---|
| 12 | VL70LF face match (step 12) — enrolled face | the person's card number arrives as a 5:x / 6:x transaction like a card; granted; strike operates |
| 13 | VL70LF — unknown face | what the reader shows and whether anything reaches the controller (no card number expected) — record it |
| 14 | VL70LF — person suspended / deleted | face removed from every reader; the face is no longer matched and the card is denied |

The test reader (firmware 2.5.1) stopped starting after its power was cut on 2026-12-12. It was repaired on 2026-12-14 with a
factory update from its own recovery page.

## 4. Open items

| # | Item | Owner |
|---|---|---|
| 1 | **VL70LF** details — **partly answered 2026-12-08** (§2: HID Amico face reader, OSDP v2 + Secure Channel setting, Wiegand, 12 V DC or PoE (datasheet PLT-08083), PIN keypad on screen, card technologies; HID user guide PLT-07752). Still open: OSDP address / baud range, LED / buzzer control from the controller, and the **output format** (bit length, layout) for a card and for a face match | SANS / NERA / HID |
| 24 | **VL70LF with Aero and face-match output** (added 2026-12-08): (a) does HID support the VL70LF on Aero X1100 over OSDP (no public statement found)? (b) on a face match, does it send the enrolled person's card number, in which format / bit length, and does that fit our 4-byte card number (§6.3)? (c) is face + card / face + PIN done in the reader, and how does that relate to the ACR `default_mode` (§7.3)? (d) what does the controller receive for an unknown face? | HID / NERA on receipt |
| 25 | **VL70LF REST API** (added 2026-12-08): documentation, how partners obtain it (HID says it offers a free REST API to partner software), authentication, endpoints to add / update / remove a person with face photo and card number, photo requirements, limits, events back (enrolled / failed), capacity (50,000 faces, 100,000 licensed), template-on-card option, HTTPS. **Step 12's plan waits for this** | HID / SANS |
| 26 | **Biometric data policy** (added 2026-12-08): applicable law and legal basis, consent text, photo retention period after enrolment, who may capture / view, how long reader-side face records stay after a person leaves | SANS Security / legal |

## 5. Questions not sent

### For HID

| # | Priority | Question | Why we ask | Answer |
|---|---|---|---|---|
| H1 | High | Is the VL70LF supported on the Aero X1100 and X1100C, over OSDP and over Wiegand? Which firmware versions are needed on both sides? | We found no public statement | |
| H2 | High | When a face matches, what does the reader send to the controller: the person's card number? In which format and how many bits, over OSDP and over Wiegand? | The controller makes the access decision from a card number | |
| H3 | High | What does it send for a card, and can the output format be configured? | It must match a card format on the controller | |
| H4 | Medium | What does the controller receive when a face is unknown? | For events and alarms | |
| H5 | Medium | Are *face and card* and *face and PIN* decided in the reader? How should the controller's access mode be set then? | To avoid asking for the PIN or card twice | |
| H6 | Medium | Which OSDP addresses and speeds does it support? Can two of them share one reader port? | We plan up to two OSDP readers per port | |
| H7 | Medium | Which keypad format does it use over Wiegand? | We support the HID 4-bit format today | |
| H8 | Low | Can the controller control the reader's light, buzzer or screen over OSDP? | Feedback to the person at the door | |
| H9 | High | How do we get the REST API documentation? We need: sign-in, add / update / remove a person with photo and card number, photo requirements, limits, events and HTTPS | To enrol people from our software | |
| H10 | High | Our test reader (firmware 2.5.1) stopped starting after its power was cut, and needed a factory update from its recovery page. Is this a known problem, and is there a fix? | A power cut at a site must not stop a reader | |

### For SANS

| # | Priority | Question | Why we ask | Answer |
|---|---|---|---|---|
| S23 | High | Which law or policy applies to face data? Who may capture and view photos, and what consent is needed? | Required before any employee is enrolled | |
| S24 | High | How long may photos and face data be kept, including after a person leaves? | To delete them on time | |
| S25 | Medium | Which doors use face recognition, and how: face only, face or card, or face and card? | It decides the reader and door settings | |
