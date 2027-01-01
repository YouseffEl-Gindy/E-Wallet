# T013: Top-up

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T006](../T006/task.md), [T007](../T007/task.md)
- **Docs:** [PRD-002](../../../PRDs/PRD-002-top-up.md), [PRD-001](../../../PRDs/PRD-001-e-wallet-overview.md), [TDR-007](../../../TDRs/TDR-007-transactional-outbox.md), [TDR-006](../../../TDRs/TDR-006-idempotency-and-concurrency.md), [TDR-005](../../../TDRs/TDR-005-double-entry-ledger.md), [TDR-018](../../../TDRs/TDR-018-api-conventions.md), [architecture](../../../engineering/architecture.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

A branch can start a top-up for a phone number. The transaction is saved as Pending together with a request for the bank in the **outbox**, and the branch can ask for its status. When a bank result is given to the Transactions module, the top-up becomes Completed (the wallet is credited) or Failed.

**Not in this task:** sending the outbox to the bank (T014) and receiving webhooks (T015). Until T014 is merged, every top-up stays Pending. The page comes in T018.

## Why

Cash in at a branch is the first way money enters a wallet (PRD-002).

## How

1. **BankIntegration:** the `OutboxMessages` table (TDR-007), and a contract to add a message inside the caller's unit of work.
2. **Transactions:** new columns for the branch ID and the bank reference (the one for the failure reason exists since [T008](../T008/task.md)). `POST /api/top-ups` for branches, with the phone number, `amountMinor` and `Idempotency-Key`. It saves the transaction and the outbox message in one unit of work and answers 202. The branch ID comes from the login.
3. **Transactions:** `ApplyBankResult`, the one path for every bank result. It only changes a transaction that is still Pending, and saves the new status and the ledger entry together (TDR-009 §6). In this task it handles top-ups.
4. `GET /api/transactions/{id}` also answers a branch, but only for operations that branch made.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T013-AC-01 | A valid top-up answers 202 Pending with the transaction ID, and creates one transaction and one outbox message. | AC-TU-01 | Integration |
| T013-AC-02 | While it is Pending, the balance and the available balance don't change, and the money can't be spent. | AC-TU-02, AC-GEN-05 | Integration |
| T013-AC-03 | The result Approved makes it Completed and raises the wallet and the company bank account by exactly the amount. The ledger total is 0. | AC-TU-03, AC-GEN-06 | Integration |
| T013-AC-04 | The result Failed makes it Failed, with the reason, and no balance changes. | AC-TU-04 | Integration |
| T013-AC-05 | The same result twice, also at the same moment, credits the wallet once. A different later result changes nothing. | AC-TU-05, AC-GEN-08 | Integration |
| T013-AC-06 | A phone number without a wallet is rejected with 404, and nothing is saved. | AC-TU-08 | Integration |
| T013-AC-07 | The transaction shows which branch made it. | AC-TU-10 | Integration |
| T013-AC-08 | If saving the outbox message fails, there is no transaction either. | TDR-007 | Integration |
| T013-AC-09 | A repeated key for the same wallet gets 409 with the first transaction's ID and status. | AC-GEN-02 | Integration |
| T013-AC-10 | 1.00 and 50,000.00 EGP are accepted. 0.99 and 50,000.01 EGP are rejected with 400, and nothing is saved. | AC-GEN-09 | Integration |
| T013-AC-11 | A customer and an admin get 403. | AC-AU-06 | Integration |
| T013-AC-12 | A branch gets 404 for an operation made by another branch. | PRD-007 §3 | Integration |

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
