# T019: Admin page: bank simulator

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T009](../T009/task.md), [T012](../T012/task.md)
- **Docs:** [PRD-005](../../../PRDs/PRD-005-bank-simulator.md), [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [TDR-017](../../../TDRs/TDR-017-bank-simulator-inside-the-wallet-app.md), [TDR-014](../../../TDRs/TDR-014-web-app.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

An admin can control the simulated bank from the web app: choose the scenario and the webhook delay, and change the status of a stored request.

**Not in this task:** any new behavior of the simulator.

## Why

We choose the bank's answers (PRD-005 §2). After this task, all three operations can be tried by hand with every scenario.

## How

1. A page in the admin area that uses the control API from T011. It shows the current scenario and delay, and lets the admin change them.
2. Each scenario has one line that says what it does, taken from PRD-005 §3.
3. The 20 latest bank requests, with reference, type, amount, status and time, and an action to change the status of a finished one.
4. The page says that it controls a simulator, and that the choice applies to every following request until it is changed.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T019-AC-01 | The page shows the current scenario and delay, and after saving, the new ones. | PRD-005 §4 | UI |
| T019-AC-02 | Choosing each of the six scenarios sends exactly that scenario. | AC-BS-01 | UI |
| T019-AC-03 | A delay of −1 or 301 shows a message and isn't saved. | AC-BS-10 | UI |
| T019-AC-04 | The list shows the 20 latest requests. Only finished ones can be changed, to Approved, Failed or Pending. | AC-BS-09 | UI |
| T019-AC-05 | A branch and a customer can't open the page. | AC-BS-08, AC-AU-06 | UI |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

None of its own. The PRDs and TDRs above already decide everything.

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
