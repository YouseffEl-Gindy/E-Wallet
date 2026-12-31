# T010: Customer pages

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T008](../T008/task.md), [T009](../T009/task.md)
- **Docs:** [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [PRD-004](../../../PRDs/PRD-004-p2p-transfer.md), [PRD-001](../../../PRDs/PRD-001-e-wallet-overview.md), [TDR-014](../../../TDRs/TDR-014-web-app.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

The customer area works. The customer sees the balance, sends money, and follows their operations in a list. An operation that is Pending updates by itself.

**Not in this task:** top-up and withdraw, which only a branch can do (T018).

## Why

This is where a customer uses P2P and sees the result of what a branch did (WA-03, WA-04).

## How

1. Home: total, held and available balance, and the latest transactions, with a way to load the next 20.
2. Send money: the recipient's phone number and the amount. The page creates the idempotency key when the form opens (TDR-014), and a new one for every new transfer.
3. Transaction page: type, amount, status, the other person's phone number for a transfer, and the reason when it Failed.
4. While a transaction shown on the page is Pending, the page asks for its status every 3 seconds, then stops and refreshes the balance (TDR-014).

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T010-AC-01 | After a transfer, the page shows Completed and the new balance. | AC-WA-01 | UI |
| T010-AC-02 | A Pending operation changes to Completed or Failed on an open page without a refresh, and the page then stops asking. | AC-WA-02 | UI |
| T010-AC-03 | A double click on Send sends the same key twice, and the customer sees one transfer. | TDR-014 | UI |
| T010-AC-04 | Not enough balance, an unknown recipient, the customer's own number, and an amount outside the limits each show their own message. | AC-P2P-02, AC-P2P-03, AC-P2P-04, AC-GEN-09 | UI |
| T010-AC-05 | An operation that Failed because the bank couldn't be reached says so and asks to try again. "Declined by the bank" and "technical error" have their own texts. | WA-05 | UI |
| T010-AC-06 | A received transfer is shown as money in, with the sender's phone number. | AC-WA-04 | UI |
| T010-AC-07 | While a withdrawal is Pending, the page shows the held amount and the lower available balance. | AC-GEN-03 | UI |
| T010-AC-08 | When the API can't be reached, the page says so and shows no wrong balance. | TDR-014 | UI |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| How often does the page ask for the status? | Every 3 seconds | 2026-12-31 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
