# Re-initialize controller (spec §3.7 rule 4a)

Proposed 2026-12-05. Closes gap 3 / R3 of `AccessControll_App_poc/HID-CONFIGURATION-REVIEW.md`: the apply engine
stops with *Failed — "Re-initialize required"* when the controller's 1853 allocations are below what 1107 asks for
(`Infrastructure.Aero/Provisioning/ConfigurationApplier.cs`), typically a controller that still holds another system's
database. The administrator has no action to fix it. Binding references: `docs/PROJECT_SPEC.md` §3.7 rule 4a, §5
(acceptance sequence), §6.1, §8.3 (402); SDK §5.15 (301). **Depends on** `docs/plans/step-9a-events-and-alarms.md`:
events must be stored before 301 erases them.

## 1. What it delivers

- A **Re-initialize controller** button on the controller page and the Live status view, shown when the last apply
  run failed with "re-initialize required" (and under *Advanced* otherwise).
- A confirmation page: what is erased (controller configuration, card database, unreported events), what happens
  next, the number of events still waiting to be collected.
- Progress on the controller page: *Collecting events → Reset sent → Waiting for reconnect → Downloading → Done /
  Failed (reason)*.

Not in scope: changing 1107 / 1105 allocations from the UI (still fixed at creation; this action is what such a
change would later reuse), firmware update, factory reset by DIP switch.

## 2. Key decisions

1. **Through the existing outbox.** New `ControllerCommandKind.Reinitialize` in `ControllerCommands`; the Gateway's
   `CommandDispatchService` runs it. The Web never talks to the controller (spec §3).
2. **A machine-readable failure reason.** Today the reason is only text. Add `ScpApplyFailure.ReinitializeRequired`
   (nullable enum on `ScpApplyRuns`, written by the Gateway) so the Web shows the button without parsing text.
3. **Never erase unreported events by default.** Before 301 the Gateway:
   1. checks the controller is accepted and online, and **no apply run is in progress** (`ConfigurationApplyService`
      exposes `IsRunning(driverScpId)`; the dispatcher waits, the apply engine starts no run while a re-initialize is
      pending);
   2. sends **402** (transaction log status) and waits until every logged transaction has been reported and stored in
      `Events` (the last stored serial reaches the controller's last logged serial);
   3. if that does not happen within a time limit (proposal 2 min), the command ends **Failed "events not collected"**
      and nothing is erased. A second, separately confirmed option *"Erase anyway"* sets a flag on the command that
      skips this wait.
4. **301, then the normal path.** After the 301 CmndStatus OK the command is *Reset sent*. The controller restarts
   and reconnects; the existing acceptance (1107 → 1105 → 1116 → 302 → 318 if the ID differs → 303) and the apply
   engine (config marker missing → full download) need no change. The command completes when the next apply run for
   that controller ends Succeeded; Failed / timeout (proposal 5 min without reconnect) is shown with its reason.
5. **Cards come back by themselves** once part 3 exists: the card sync plan (`step-5-8-card-thin-slice.md` §2.2)
   already resends every card when the ID report's `db_active` differs from the applied count. Before part 3 there
   are no cards to lose.
6. **Event serials restart after 301**: already handled by the `(ScpId, TransactionSerial, OccurredAtUtc)` key.
7. **Audit**: who asked, when, the "erase anyway" choice and each stage time are stored on the command row.

## 3. Changes by layer

| Layer | Change |
|---|---|
| Domain | `ControllerCommandKind.Reinitialize`; `ControllerCommand` gains stage + `EraseUnreportedEvents` flag; `ScpApplyFailure` enum. |
| Application | `IControllerCommandService.RequestReinitialize(scpId, eraseUnreported)` (rejects when offline or one is already pending); controller-page query returns the failure kind and the pending re-initialize. |
| Infrastructure | Columns + migration `AddReinitialize`. |
| Infrastructure.Aero | `ControllerSessionCommands.ResetScp` (301) and `TransactionLogStatus` (402); map the 402 reply (today `OtherReply`) — **reply field names read from the wrapper / SDK before coding**; `ConfigurationApplier` returns the failure kind. |
| Gateway | `CommandDispatchService`: re-initialize state machine (§2.3–2.4); `ConfigurationApplyService.IsRunning` + hold while pending; stage updates on reconnect and on the next run's outcome. |
| Web | Button, confirmation page (`Features/Scps/Views/Reinitialize.cshtml`), progress panel, policy `HardwareConfiguration`. |

## 4. Build order

1. Failure kind on the run (no behaviour change) → the button appears for the right runs.
2. 402 decode + "events still to collect" on the confirmation page.
3. 301 command + dispatcher state machine + apply-engine hold.
4. Spec: §3.7 rule 4a "implemented", §8.3 402 used, §12 bench items below.

## 5. Open questions (bench, before relying on it)

1. Does 301 keep the X1100's network settings (IP Client host, TLS) and its programmed SCP ID? If the ID is lost the
   existing 318 path re-programs it; if the host address is lost, re-initialize from the host is impossible and the
   page must say so.
2. How long from 301 to the controller reconnecting? Sets the 5-minute proposal.
3. What 402 reports while transactions are still unreported, and whether reporting must be on (303) for them to
   arrive — decides §2.3 step 2.
4. Is 301 refused while a download or a card command is in progress?
5. Spec open item 20(b): if the X1100's 1853 counts never equal 1107's, the "re-initialize required" rule itself
   needs adjusting first, or every controller would ask for a reset.
