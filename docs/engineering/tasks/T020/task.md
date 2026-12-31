# T020: Reconciliation: finish stuck operations

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T016](../T016/task.md)
- **Docs:** [PRD-006](../../../PRDs/PRD-006-reconciliation.md), [TDR-011](../../../TDRs/TDR-011-reconciliation-job.md), [TDR-009](../../../TDRs/TDR-009-retry-and-fault-tolerance.md), [TDR-008](../../../TDRs/TDR-008-background-worker-technology.md), [architecture](../../../engineering/architecture.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

A job runs every 5 minutes, finds operations that are Pending for more than 2 minutes, asks the bank for their status, and applies it. A lost webhook is now fixed without anyone doing anything.

**Not in this task:** correcting operations that are already Completed or Failed, and the lists for the admin (T021).

## Why

A webhook can get lost, and until then the operation stays Pending and a withdrawal's money stays held (PRD-006 §1).

## How

1. **Reconciliation:** `ReconciliationJob`, a `BackgroundService` with a `PeriodicTimer`. The 5 minutes and the 2 minutes are configuration values (TDR-011).
2. It skips operations whose outbox message isn't sent yet, because the worker is still busy with them.
3. A final status goes through `ApplyBankResult`, the same path as the webhook. Still Pending → nothing. Not found → a discrepancy.
4. Tables: `Runs` (start, end, counts, errors) and `Discrepancies`, with a unique index on the transaction ID. Transactions that have one are skipped in later runs (RC-R5).
5. An error on one operation is logged, and the run goes on with the next.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T020-AC-01 | A top-up under "Webhook fails" becomes Completed after the next run, and the wallet is credited. | AC-RC-01, AC-TU-07 | Integration |
| T020-AC-02 | A withdrawal under "Webhook fails" becomes Completed after the next run: the hold is gone and the entry is posted. | AC-RC-02, AC-WD-08 | Integration |
| T020-AC-03 | When the bank's record says Failed, the withdrawal becomes Failed and the hold is released. | AC-RC-02, AC-WD-08 | Integration |
| T020-AC-04 | When the webhook and the job bring the same result at the same moment, the ledger has the entry once. | AC-RC-05 | Integration |
| T020-AC-05 | An operation that is Pending for 1 minute 59 seconds isn't checked. One that is Pending for more than 2 minutes is. | PRD-006 §6 | Integration |
| T020-AC-06 | An operation whose message isn't sent yet is skipped. | TDR-011 | Integration |
| T020-AC-07 | When the bank is still Pending, nothing changes and no discrepancy is recorded. | RC-03 | Integration |
| T020-AC-08 | When the bank has no record of a request we sent, one discrepancy is recorded, also after several runs, and the operation stays Pending. | RC-04, RC-R5 | Integration |
| T020-AC-09 | Each run leaves a record with start, end and counts. | AC-RC-06 | Integration |
| T020-AC-10 | When the bank can't be reached for one operation, the others are still checked, and the next run still starts. | TDR-011 | Integration |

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
