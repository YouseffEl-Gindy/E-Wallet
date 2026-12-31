# T022: Admin page: corrections and discrepancies

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T017](../T017/task.md), [T021](../T021/task.md)
- **Docs:** [PRD-006](../../../PRDs/PRD-006-reconciliation.md), [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [TDR-014](../../../TDRs/TDR-014-web-app.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

An admin sees in the web app which corrections still need cash to be settled, and which differences the system couldn't fix. The admin marks each one as handled after dealing with it.

**Not in this task:** the page with all transactions (T024), and any way to change a balance (PRD-007 §3).

## Why

These are the cases only a person can finish (PRD-006 §2 and §4).

## How

1. Two lists in the admin area, using the addresses from T021: corrections with "cash not settled", and open discrepancies.
2. Each row shows the phone number, type, amount, branch, our status, the bank's status or the old and new status, and the time.
3. "Mark as handled" asks for confirmation, then saves who did it and when. Handled items can still be seen.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T022-AC-01 | A corrected top-up or withdrawal is on the list as "cash not settled" until it is marked as handled. | AC-RC-09 | UI |
| T022-AC-02 | An open discrepancy is shown with our status and what the bank said, including "no record". | PRD-006 §3 | UI |
| T022-AC-03 | After "mark as handled", the item leaves the open list, and shows who handled it and when. | PRD-006 §4 | UI |
| T022-AC-04 | An empty list says that there is nothing to handle. | PRD-007 §3 | UI |
| T022-AC-05 | The page has no way to change a balance or a status, and shows no national ID number. | AC-AU-09, AU-07 | UI |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| How much of the admin area is in this plan? | Branches, corrections and discrepancies (and the simulator's controls). The page with all transactions was added later the same day, as T024 | 2026-12-31 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
