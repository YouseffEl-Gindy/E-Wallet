# T024: Admin page: all transactions

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T008](../T008/task.md), [T016](../T016/task.md), [T017](../T017/task.md)
- **Docs:** [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [PRD-001](../../../PRDs/PRD-001-e-wallet-overview.md), [TDR-014](../../../TDRs/TDR-014-web-app.md), [TDR-018](../../../TDRs/TDR-018-api-conventions.md), [TDR-013](../../../TDRs/TDR-013-authentication-and-authorization.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

An admin can see every top-up, withdrawal and transfer of all customers in the web app, view only, and can find one by phone number, by status, or by both.

**Done before T023**, although its number is higher: numbers are never reused or moved.

**Not in this task:** changing anything about a transaction (PRD-007 §3), filters by type, branch or date, and the lists of corrections and discrepancies (T022).

## Why

The admin may see all transactions (PRD-007 §3). When a customer or a branch reports a problem, the admin has the phone number and needs to find the operation.

## How

1. **Transactions:** `POST /api/admin/transactions/search`, for admins only, with an optional phone number and an optional status. It returns the newest first, 20 at a time. The phone number is sent in the body, so it doesn't end up in web server logs (same reason as in T006).
2. Each row has the time, type, amount, status, failure reason, the customer's phone number, the recipient's for a transfer, and the branch for a top-up or withdrawal.
3. The phone number is accepted in the formats of PRD-007 AU-08. For a transfer, it matches the sender and the recipient.
4. A page in the admin area with the two filters and the list, and a way to load the next 20.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T024-AC-01 | An admin gets the top-ups, withdrawals and transfers of all customers, newest first, 20 at a time, with none repeated or missing. | AC-AU-15, AC-WA-05 | Integration |
| T024-AC-02 | Each row has the fields listed in How 2, and a transfer appears once, with both phone numbers. | WA-10 | Integration |
| T024-AC-03 | A phone number, in any accepted format, returns only that customer's operations, including transfers they received. | AC-WA-05 | Integration |
| T024-AC-04 | The status filter returns only that status, and both filters together return only what matches both. | AC-WA-05 | Integration |
| T024-AC-05 | An invalid phone number or status is rejected with 400. A valid number without operations gives an empty list. | AC-WA-05, TDR-018 | Integration |
| T024-AC-06 | A customer and a branch get 403, and a request without a login gets 401. | AC-AU-15 | Integration |
| T024-AC-07 | No answer and no log contains a national ID number. | AU-07 | Integration |
| T024-AC-08 | The page shows the list, applies both filters, loads the next 20, and says so when nothing matches. | AC-WA-05 | UI |
| T024-AC-09 | The page has nothing that changes a transaction or a balance. | AC-AU-09, AC-AU-15 | UI |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| When is the page built? | In this plan as T024, before the T023 check | 2026-12-31 |
| How does the admin find a transaction? | Filter by phone number and status | 2026-12-31 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
