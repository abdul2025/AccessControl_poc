# Questions for SANS

Access control project · HID Aero controllers · prepared 2026-12-17

Please write the answer in the last column, or send a document and note its name there.

**Priority:** **High** = can change the scope, the equipment or the schedule · **Medium** = needed before that part is built ·
**Low** = needed later

## 1. Installed equipment

| # | Priority | Question | Why we ask | Answer |
|---|---|---|---|---|
| S1 | High | Which controller models are installed today, and how many of each? Will older controllers be replaced with HID Aero? | We support the HID Aero X1100 and X1100C. Other models may need a different interface | |
| S2 | High | Which card readers are installed, and how many of each? Please send the **full part number** from the label on the back, and say which have a keypad | Some readers support only Wiegand, others support OSDP too | |
| S3 | High | How is each reader connected today: OSDP or Wiegand? What is the cable type and length? | One board takes 4 OSDP readers but only 2 Wiegand readers. The longest cable is about 610 m for OSDP and 150 m for Wiegand | |
| S4 | High | Which cards are in use? For each organization (SANS, NERA, SACA), please give the card type, number of bits, facility codes and card number range (lowest to highest), and a few sample cards | The controller must know the card format to read the number. It finds a card by its number only, so the same number in two organizations would share one set of permissions | |
| S5 | Medium | Does "25 readers per controller" describe the installed controllers, or is it a design rule? | One controller can manage up to 64 readers | |
| S6 | Medium | Please send a list of the doors, gates and turnstiles at the first site, and for each one: entry reader, exit reader, exit button, door contact and lock type | To plan boards, inputs and relays | |
| S7 | Medium | Which turnstile models are used, and how are they wired? | Turnstiles need their own setting | |
| S8 | Medium | Main HQ Gate is about 500 m from Building One. Is there a guard building at the gate, with power and network? | It decides whether the gate gets its own controller | |
| S34 | High | IDCube allows only 8 access groups per card. Is this a limit of the IDCube software, or of how IDCube set up the controllers? Please ask the IDCube supplier for the values configured on the existing HID controllers: commands **1107** (`nAlvl`, `oper_type`, `nOperModes`) and **1105** (`nAlvl`, number of PIN digits, card number size) | We allow 32 levels per card. We can read the 1105 values from a controller ourselves, but not the 1107 ones, and they must match our software or no card can be sent. Changing them erases the cards stored on that controller, which our software then sends again | |

## 2. Locations and access rules

| # | Priority | Question | Why we ask | Answer |
|---|---|---|---|---|
| S9 | Medium | What are the final names and number of security levels, and how often is access reviewed for each? | We start with *General* (every 12 months) and *Restricted* | |
| S10 | Medium | What does *access group* mean in the requirement document? We assume: several access levels given together by job role | The document names it but does not define it | |
| S11 | Medium | What does *time zone* mean in an access schedule: a named period such as "Working hours", or a real time zone? | All sites are in Saudi Arabia | |
| S12 | Low | Are there managers who own or approve access for a whole city or region? | Today, owners are planned for a site, building, area or room | |
| S13 | Medium | Will SACA use the same system, or a separate one? If the same, can its card numbers repeat SANS or NERA numbers? | Card numbers must be unique in one system | |

## 3. How doors should behave

| # | Priority | Question | Why we ask | Answer |
|---|---|---|---|---|
| S14 | Medium | After how long should a door left open raise an alarm: 5 or 10 minutes? | The meeting minutes say 5–10 minutes; we use 5 now | |
| S15 | High | Which doors are emergency exits, and how does the fire alarm release the doors? | The release must work by hardware, not by card, software or network | |
| S16 | Medium | If a controller loses contact with one of its boards, that board's doors stay locked and the exit button still works. Is this right for every door? | It is the current setting for all doors | |
| S17 | Medium | Is any local way to open doors needed during an outage, apart from the exit button? | Mentioned in the meeting minutes | |
| S18 | Low | Which doors need *first card unlock* (the door stays open after the first valid card)? Does any valid card count, or only some people? | It needs its own design | |
| S19 | Low | Who needs a longer door opening time, for example people with reduced mobility? How long? | HID supports a second opening time for marked cards | |
| S20 | Low | Which reader light (LED), buzzer and advanced control options are used today? | To offer only what is needed | |
| S21 | Low | Anti-passback: where is it needed? Which mode applies if a reader is in two groups, one *soft* and one *hard*? | HID sets the mode for each reader, not for each group. It also works only within one controller | |
| S22 | Low | Guard tours: are the existing door readers enough as checkpoints? Are readers without a door needed, for example for attendance or an assembly point? | We do not plan readers without a door now | |
| S30 | High | How many digits should a PIN have? Will all sites use the same length? | It is set once on each controller, from 4 to 15 digits. Changing it later erases the controller's cards, which must be sent again | |
| S31 | Medium | What should happen when someone enters a *duress PIN* (their PIN with the last digit one higher, meaning "I am being forced")? Who must be alerted? | HID controllers always accept it at *card and PIN* doors, so staff must know about it | |
| S32 | High | Who orders the cards, and from which supplier? Who chooses the facility codes and card numbers? | The number is already inside the card when we receive it. We need to know who can keep new numbers from repeating | |
| S33 | Medium | Do you have your own card encoder (it writes the number into the card), or only a printer (picture and name)? Is the number printed on the card the same as the number inside it? | It decides whether numbers can be changed on site, and whether staff can type the printed number | |

## 4. IT, integration and schedule

| # | Priority | Question | Why we ask | Answer |
|---|---|---|---|---|
| S26 | Medium | Which Windows server and service account will run the controller service? Who opens the firewall for TCP port 3001? | The controllers connect to this server | |
| S27 | Medium | Which certificates should be used for encrypted connections between controllers and the server, and who issues them? | Needed before production | |
| S28 | Medium | When will the iHub interface and its documentation be available? | Employees, departments and job roles come from it | |
| S29 | High | The delivery schedule ends *Requirements* on 31 December 2026, after *Development* (17 August) and *UAT* (30 September). What are the correct dates? | The order does not work | |
