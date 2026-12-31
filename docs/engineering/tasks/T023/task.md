# T023: Try everything on the demo

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T010](../T010/task.md), [T018](../T018/task.md), [T019](../T019/task.md), [T022](../T022/task.md), [T024](../T024/task.md)
- **Docs:** [PRD-001](../../../PRDs/PRD-001-e-wallet-overview.md), [PRD-002](../../../PRDs/PRD-002-top-up.md), [PRD-003](../../../PRDs/PRD-003-withdraw.md), [PRD-004](../../../PRDs/PRD-004-p2p-transfer.md), [PRD-005](../../../PRDs/PRD-005-bank-simulator.md), [PRD-006](../../../PRDs/PRD-006-reconciliation.md), [TDR-016](../../../TDRs/TDR-016-repository-ci-and-hosting.md), [TDR-017](../../../TDRs/TDR-017-bank-simulator-inside-the-wallet-app.md), [TDR-019](../../../TDRs/TDR-019-web-app-hosting-and-tools.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

Proof that top-up, withdraw and P2P work on the real demo (Vercel and Azure), with every scenario of the bank simulator. The steps are written down, so the owner can repeat them by hand at any time.

**Not in this task:** new features. A bug found here is fixed here if it is small. Otherwise it becomes its own task.

## Why

The tests prove each part alone. This proves the whole path, with the free plans, the sleep and the real addresses.

## How

1. A guide, `docs/engineering/try-it.md`: which logins are needed, and for each check what to press and what should happen. It has no passwords, and only made-up people (TDR-016).
2. Go through the guide on the demo with one admin, one branch and two customers, and write the results in Verification.
3. README: a link to the guide, and a "Status" that says what works now.

The scenario "Change a stored status" and the lost webhook need the next reconciliation run, so allow up to 7 minutes for them.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T023-AC-01 | Top-up of 100 EGP under Pending → Approved: Completed on the branch page without a refresh, and the customer's balance is 100.00 EGP. | AC-TU-03, AC-WA-02 | Check on the demo |
| T023-AC-02 | A sends 30 EGP to B: A has 70.00 EGP, B has 30.00 EGP, and both see it in their list. | AC-P2P-01, AC-WA-01 | Check on the demo |
| T023-AC-03 | A withdrawal of 50 EGP: held while Pending, and after Completed the balance is 20.00 EGP. | AC-WD-02, AC-WD-04 | Check on the demo |
| T023-AC-04 | Approve, Fail and Pending → Failed each give the described result for a top-up and for a withdrawal. | AC-BS-01 | Check on the demo |
| T023-AC-05 | "Bank unavailable": Failed after about 1 to 2 minutes with the text to try again, and the held money is free again. | AC-TU-09, AC-WD-09 | Check on the demo |
| T023-AC-06 | "Webhook fails": the operation is finished by reconciliation within about 7 minutes. | AC-RC-01, AC-RC-02 | Check on the demo |
| T023-AC-07 | A Completed top-up changed to Failed at the bank is corrected, and is on the admin's list. | AC-RC-03, AC-RC-09 | Check on the demo |
| T023-AC-08 | The same after the customer spent the money: nothing changes, and a discrepancy is on the admin's list. | AC-RC-07 | Check on the demo |
| T023-AC-09 | The admin finds the operations above on the page with all transactions, by phone number and by status. | AC-WA-05 | Check on the demo |
| T023-AC-10 | After the app has slept, the first visit works without an error, even if it is slow. | TDR-016 | Check on the demo |
| T023-AC-11 | After all checks, the sum of all ledger accounts in the demo database is 0. | AC-GEN-06 | Check on the demo |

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
