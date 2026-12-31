# T003: Ledger holds and available balance

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T002](../T002/task.md)
- **Docs:** [TDR-005](../../../TDRs/TDR-005-double-entry-ledger.md), [TDR-006](../../../TDRs/TDR-006-idempotency-and-concurrency.md), [PRD-001](../../../PRDs/PRD-001-e-wallet-overview.md), [PRD-003](../../../PRDs/PRD-003-withdraw.md), [architecture](../../../engineering/architecture.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

The Ledger module can **hold** money: set it aside so that it stays in the balance but can't be spent. It knows the balance, the held amount and the **available balance** (balance − held), and it refuses every debit above the available balance, even when two arrive at the same moment.

**Not in this task:** the withdraw operation that uses holds (T016) and the P2P operation (T007).

## Why

Holds let a customer keep using the rest of the wallet while a withdrawal is Pending (BR-05, BR-12).

## How

1. Tables: `Holds` (account, transaction ID, amount, status Active / Captured / Released), and `HeldAmount` on `Accounts` (TDR-005).
2. `CHECK` constraints on customer accounts: `HeldAmount >= 0` and `Balance - HeldAmount >= 0`.
3. Contract: place a hold, capture it (posts the journal entry and closes the hold), release it, and get balance / held / available.
4. Every debit takes an update lock on the account row, then checks the available balance, then writes (TDR-006). A movement between two wallets locks both rows, lowest account ID first.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T003-AC-01 | A hold of X lowers the available balance by X, and the balance doesn't change. | AC-GEN-03 | Integration |
| T003-AC-02 | A hold equal to the available balance is accepted. One piaster more is refused, and nothing is saved. | BR-12 | Integration |
| T003-AC-03 | Capturing a hold posts the entry, lowers the balance by the amount and closes the hold. The ledger total is 0. | AC-GEN-06, TDR-005 | Integration |
| T003-AC-04 | Releasing a hold returns the available balance to its earlier value and posts nothing. | TDR-005 | Integration |
| T003-AC-05 | A hold that is already captured or released can't be closed again. | TDR-005 | Integration |
| T003-AC-06 | A debit above the available balance is refused, even when the total balance would cover it. | BR-12 | Integration |
| T003-AC-07 | With 100 EGP, two holds of 70 EGP at the same moment: exactly one is accepted. | AC-GEN-07 | Integration |
| T003-AC-08 | Many transfers A→B and B→A at the same moment all finish, without a deadlock, and the total is unchanged. | TDR-006 | Integration |
| T003-AC-09 | The database itself refuses a row where the held amount is above the balance. | TDR-005 | Integration |
| T003-AC-10 | The held amount equals the sum of the account's active holds. | TDR-005 | Integration |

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
