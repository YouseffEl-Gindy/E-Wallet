# T016: Withdraw

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T003](../T003/task.md), [T015](../T015/task.md)
- **Docs:** [PRD-003](../../../PRDs/PRD-003-withdraw.md), [PRD-001](../../../PRDs/PRD-001-e-wallet-overview.md), [TDR-005](../../../TDRs/TDR-005-double-entry-ledger.md), [TDR-006](../../../TDRs/TDR-006-idempotency-and-concurrency.md), [TDR-007](../../../TDRs/TDR-007-transactional-outbox.md), [TDR-009](../../../TDRs/TDR-009-retry-and-fault-tolerance.md), [architecture](../../../engineering/architecture.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

A branch can start a withdrawal for a customer whose identity it confirmed. The amount is held while the operation is Pending. When the bank approves, the hold becomes a real debit. When it fails, the hold is released.

**Not in this task:** the page with the ID check (T018), and lost webhooks (T020).

## Why

Cash out at a branch is the third core operation (PRD-003).

## How

1. **Transactions:** a new column "identity confirmed", and `POST /api/withdrawals` for branches, with the phone number, `amountMinor`, `identityConfirmed` and `Idempotency-Key`.
2. The transaction, the hold and the outbox message are saved in one unit of work (architecture §7.2). The answer is 202.
3. `ApplyBankResult` learns withdrawals: Approved captures the hold and posts the entry; Failed releases it. The worker and the webhook need no change of their own.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T016-AC-01 | A valid withdrawal answers 202 Pending and creates the transaction, a hold and one outbox message together. The balance stays, and the available balance drops by the amount. | AC-WD-02, AC-GEN-03 | Integration |
| T016-AC-02 | If one of the three can't be saved, none is. | AC-WD-02 | Integration |
| T016-AC-03 | A withdrawal above the available balance is rejected with 422, and nothing is saved. | AC-WD-01 | Integration |
| T016-AC-04 | Without a confirmed identity it is rejected with 422, and nothing is saved. | AC-WD-10 | Integration |
| T016-AC-05 | With 100 EGP and a Pending withdrawal of 70 EGP, a transfer of 30 EGP works and one of 31 EGP is rejected. | AC-WD-03, AC-GEN-04 | Integration |
| T016-AC-06 | On Approved it becomes Completed, the balance and the company bank account drop by the amount, and the hold is gone. The ledger total is 0. | AC-WD-04, AC-GEN-06 | Integration |
| T016-AC-07 | On Failed it becomes Failed, and the available balance is back to its earlier value. | AC-WD-05 | Integration |
| T016-AC-08 | When the worker sends the same withdrawal twice, the bank has one record and the wallet is debited once. | AC-WD-06 | Integration |
| T016-AC-09 | A repeated webhook changes nothing the second time. | AC-WD-07 | Integration |
| T016-AC-10 | When the bank is still unreachable after the last attempt, it becomes Failed with "bank unreachable", and the hold is released. The same happens at once with "technical error" after a 4xx. | AC-WD-09, TDR-009 | Integration |
| T016-AC-11 | The transaction shows the branch and that the identity was confirmed. | AC-WD-11 | Integration |
| T016-AC-12 | A withdrawal and a transfer at the same moment never spend more than the available balance. | AC-GEN-07 | Integration |
| T016-AC-13 | A repeated key gets 409, and amounts just outside the limits get 400. In both cases no new transaction, hold or outbox message is saved. | AC-GEN-02, AC-GEN-09 | Integration |
| T016-AC-14 | A customer and an admin get 403. | AC-AU-06 | Integration |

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
