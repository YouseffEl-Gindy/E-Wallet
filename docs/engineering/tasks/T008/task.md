# T008: Customer balance, status and history

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T007](../T007/task.md)
- **Docs:** [PRD-001](../../../PRDs/PRD-001-e-wallet-overview.md), [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [TDR-005](../../../TDRs/TDR-005-double-entry-ledger.md), [TDR-018](../../../TDRs/TDR-018-api-conventions.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

A logged-in customer can read their own wallet: the balance (total, held, available), the status of one transaction, and the list of their transactions.

**Not in this task:** the status for branches (T013), the view of all transactions for admins (T024), and the pages (T010).

## Why

The customer must be able to follow their operations (PRD-001 §3), and there are no notifications (BR-19).

## How

1. **Wallets:** `GET /api/wallet` returns `balanceMinor`, `heldMinor` and `availableMinor` from the Ledger.
2. **Transactions:** `GET /api/transactions/{id}` returns type, amount, status, the reason if it Failed, and the times.
3. **Transactions:** `GET /api/transactions` returns the customer's top-ups, withdrawals and transfers, including received ones, newest first, 20 at a time. A transfer shows its direction and the other person's phone number.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T008-AC-01 | The answer shows total, held and available, and available = total − held. | AC-GEN-03, PRD-001 §3 | Integration |
| T008-AC-02 | A customer who asks for someone else's transaction gets 404, the same answer as for one that doesn't exist. | AC-AU-05 | Integration |
| T008-AC-03 | The sender and the recipient of a transfer can both see it, each with the other's phone number and the right direction. | AC-WA-04 | Integration |
| T008-AC-04 | With 25 transactions, the first page has the newest 20 and the second page the other 5, with none repeated or missing. | AC-WA-04 | Integration |
| T008-AC-05 | A customer without transactions gets an empty list. | AC-WA-04 | Integration |
| T008-AC-06 | No answer contains anyone's national ID number. | AU-07 | Integration |
| T008-AC-07 | A branch and an admin get 403 on the balance and the list. | PRD-007 §3 | Integration |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| What does the customer's list show? | Own operations, including received transfers, with the other person's phone number, newest first, 20 at a time | 2026-12-31 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
