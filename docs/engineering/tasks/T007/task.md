# T007: P2P transfer

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T003](../T003/task.md), [T005](../T005/task.md)
- **Docs:** [PRD-004](../../../PRDs/PRD-004-p2p-transfer.md), [PRD-001](../../../PRDs/PRD-001-e-wallet-overview.md), [TDR-006](../../../TDRs/TDR-006-idempotency-and-concurrency.md), [TDR-005](../../../TDRs/TDR-005-double-entry-ledger.md), [TDR-018](../../../TDRs/TDR-018-api-conventions.md), [architecture](../../../engineering/architecture.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

A logged-in customer can send money to another customer's phone number. The money moves at once, and the transaction is saved as Completed. This is the first of the three operations, so it also creates the `Transactions` table and the check for repeated requests.

**Not in this task:** the balance and history addresses (T008) and the page (T010).

## Why

P2P is one of the three core operations (PRD-004). It needs no bank, so it proves the transaction and ledger parts before the bank is involved.

## How

1. **Transactions:** the `Transactions` table (ID, a GUID made by our code before saving, as the ledger expects since [T002](../T002/task.md); wallet, type, amount, status, idempotency key, timestamps, and the recipient's wallet for P2P), with a unique index on wallet and idempotency key (TDR-006).
2. The limits of BR-11 in one place, used by all three operations.
3. `POST /api/transfers` with the recipient's phone number, `amountMinor` and the `Idempotency-Key` header. The sender is always the logged-in customer, never a value in the request.
4. Checks in the order of PRD-004 §3: the key, the recipient, the amount and the available balance. Then the transaction and the ledger entry are saved in one unit of work, following the flow in architecture §7.3.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T007-AC-01 | A valid transfer answers 200 Completed, and moves exactly the amount from sender to recipient. The ledger total stays 0, and the company bank account doesn't change. | AC-P2P-01, AC-GEN-06 | Integration |
| T007-AC-02 | A transfer above the available balance is rejected with 422, no balance changes and nothing is saved. | AC-P2P-02 | Integration |
| T007-AC-03 | A transfer to the sender's own number, written in any accepted format, is rejected with 422. | AC-P2P-03 | Integration |
| T007-AC-04 | A transfer to a number without a wallet is rejected with 404. | AC-P2P-04 | Integration |
| T007-AC-05 | With 100 EGP and a hold of 70 EGP, sending 30 EGP works and 31 EGP is rejected. | AC-P2P-05 | Integration |
| T007-AC-06 | A repeated key gets 409 with the first transaction's ID and status, and the money moves once, also when both requests arrive at the same moment. | AC-P2P-06, AC-GEN-02 | Integration |
| T007-AC-07 | The key of a rejected transfer can be used again. | TDR-006 | Integration |
| T007-AC-08 | 1.00 and 50,000.00 EGP are accepted. 0.99 and 50,000.01 EGP are rejected with 400, and nothing is saved. | AC-GEN-09 | Unit, Integration |
| T007-AC-09 | A request without an `Idempotency-Key` is rejected with 400. | TDR-006 | Integration |
| T007-AC-10 | Two transfers at the same moment never spend more than the available balance. | AC-GEN-07 | Integration |
| T007-AC-11 | A branch and an admin get 403. | PRD-007 §3 | Integration |
| T007-AC-12 | If saving fails in the middle, neither wallet changes and no transaction is saved. | P2P-04 | Integration |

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
