# T021: Reconciliation: corrections and discrepancies

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T020](../T020/task.md)
- **Docs:** [PRD-006](../../../PRDs/PRD-006-reconciliation.md), [TDR-011](../../../TDRs/TDR-011-reconciliation-job.md), [TDR-005](../../../TDRs/TDR-005-double-entry-ledger.md), [TDR-006](../../../TDRs/TDR-006-idempotency-and-concurrency.md), [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [architecture](../../../engineering/architecture.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

The job also compares operations that finished in the last 7 days with the bank. When the bank says something else, our status and the money are changed to match, and the correction is recorded. If the customer already spent the money, nothing changes and a discrepancy is recorded for a person. An admin can read both lists and mark items as handled.

**Not in this task:** the admin page (T022).

## Why

The bank is the source of truth (BR-10), and cash that already changed hands must be settled by a person (PRD-006 §4).

## How

1. **Transactions:** `CorrectToBankStatus` (TDR-011): the new status, the correcting ledger entry from PRD-006 §4 and the correction record are saved in one unit of work, and only if the status is still the one that was read. A correction to Failed gets the reason "declined by the bank", and a correction to Completed clears the reason: the database refuses anything else ([T008](../T008/task.md)).
2. A correction that takes money checks the available balance under the same lock as any debit. If it isn't enough, nothing changes and a discrepancy is recorded.
3. **Reconciliation:** a `Corrections` table (transaction, old and new status, run, time, cash settled or not, who and when). The 7 days are a configuration value.
4. For admins only: `GET /api/corrections`, `GET /api/discrepancies`, and `POST /api/corrections/{id}/handled` and `POST /api/discrepancies/{id}/handled`, which save who did it and when.
5. P2P transfers are never checked (RC-06).

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T021-AC-01 | A Completed top-up that the bank changes to Failed becomes Failed after the next run, and the credit is reversed with a new entry. | AC-RC-03 | Integration |
| T021-AC-02 | A Failed withdrawal that the bank shows as Approved becomes Completed, and the wallet is debited. | AC-RC-04 | Integration |
| T021-AC-03 | A Failed top-up that the bank shows as Approved credits the wallet, and a Completed withdrawal that the bank shows as Failed gives the money back. | PRD-006 §4 | Integration |
| T021-AC-04 | After every correction the ledger total is 0, and the old entries are unchanged. | AC-GEN-06, BR-07 | Integration |
| T021-AC-05 | A Completed top-up of 100 EGP that the bank changes to Failed, with only 40 EGP available: status and balance don't change, and there is one open discrepancy, also after several runs. | AC-RC-07 | Integration |
| T021-AC-06 | A withdrawal at the same moment as a correction never brings the available balance below 0. | AC-GEN-07 | Integration |
| T021-AC-07 | Failed with "bank unreachable" and no record at the bank: no discrepancy. Any other finished operation without a record: one discrepancy. | AC-RC-08, RC-04 | Integration |
| T021-AC-08 | When the bank says Pending for a finished operation, nothing changes and one discrepancy is recorded. Later runs skip it. | RC-05, RC-R5 | Integration |
| T021-AC-09 | After a discrepancy is marked as handled, later runs neither correct that transaction nor add another discrepancy. | RC-R5 | Integration |
| T021-AC-10 | Each correction records the old and new status, the time and the run, and is listed as "cash not settled" until an admin marks it as handled. | AC-RC-06, AC-RC-09 | Integration |
| T021-AC-11 | Operations that finished more than 7 days ago, and P2P transfers, aren't checked. | PRD-006 §6, RC-06 | Integration |
| T021-AC-12 | Customers and branches get 403 on the lists and on "handled". | PRD-007 §3 | Integration |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| When we are finished and the bank says Pending, does the job check again? | No. A person handles it, and later runs skip it (RC-05 was changed) | 2026-12-31 |
| Which reason does a transaction get when the bank changes it to Failed? | "Declined by the bank", because the bank itself says Failed. No new reason (from the review of T008) | 2027-01-01 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
