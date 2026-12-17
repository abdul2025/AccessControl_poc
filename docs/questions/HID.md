# Questions for HID

HID Aero X1100 / X1100C integration · prepared 2026-12-17

Our software is a host application on the HID Aero SDK (driver 4.7.1.41, .NET 10). Readers will use **both OSDP and Wiegand**.

**Priority:** **High** = blocks our work or could change the design · **Medium** = needed before that part is released ·
**Low** = good to know

## 1. Aero SDK and controllers

| # | Priority | Question | Why we ask | Answer |
|---|---|---|---|---|
| H11 | High | What is the password for `HID_aero_4_8_1_3.zip`? Which SDK version do you recommend for a new project? | The files inside are encrypted | |
| H12 | Medium | Is the .NET wrapper supported on .NET 10? | Our application runs on it | |
| H13 | High | Which device ID and hardware ID does an X1100C report, and which model number should be used for its built-in board? What changes with DIP switch 4 ON? | The Getting Started guide and the SDK specification do not agree | |
| H14 | Medium | Does transaction reporting (command 303) restart from the transaction's serial number, or from another index? | To recover missed events without gaps | |
| H15 | Medium | Please confirm our memory plan for one controller: 100,000 cards with 64-bit card numbers, 5,000 access levels and 32 access levels per card | Before we deploy this size | |
| H16 | Medium | What do you recommend for encrypted controller connections in production: which certificates, and how are they installed and renewed? | Production security | |

## 2. Readers and doors

| # | Priority | Question | Why we ask | Answer |
|---|---|---|---|---|
| H17 | Medium | With four OSDP readers on one board, are readers 0 and 2 on the READER 1 port, and 1 and 3 on READER 2? | Our software uses this layout, taken from your sample file | |
| H18 | Medium | When a reader changes from OSDP to Wiegand, must command 112 be sent first with LED mode 10, and then with the Wiegand settings? | The specification lists the mode but not when to use it | |
| H19 | Medium | How long does a reader stay in linking mode for OSDP Secure Channel? Must it be linked again after a controller reset or a reader replacement? | For installation instructions | |
| H20 | Medium | How should an emergency exit be configured that has only a door contact, with no reader and no lock? | We need forced-open and held-open alarms | |
| H21 | Medium | How should a turnstile with a reader in **each direction** be configured? | The specification offers turnstile *or* paired readers, not both | |
| H22 | Low | What is the recommended way to build *first card unlock*? | We found no single setting | |
| H23 | Low | Does a single-door exception for a card (command 1220) stay when the card is sent again (command 8304)? | It decides the order of our updates | |
| H24 | Medium | How can we tell from the part number whether an iCLASS SE or multiCLASS SE reader supports OSDP? Which of them can be upgraded with the OSDP kit? | Existing sites may have these readers | |
| H25 | Low | Do any HID Proximity readers (ProxPoint Plus, MiniProx, MaxiProx, ThinLine II) support OSDP? | Their product pages list only other interfaces | |
