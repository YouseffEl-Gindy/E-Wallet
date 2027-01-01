# T008: Customer balance, status and history

- **Status:** Done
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
2. **Transactions:** `GET /api/transactions/{id}` returns type, amount, status, the reason if it Failed, and the times. This task adds the column for the reason: declined by the bank, bank unreachable, or technical error.
3. **Transactions:** `GET /api/transactions` returns the customer's top-ups, withdrawals and transfers, including received ones, newest first, 20 at a time. A transfer shows its direction and the other person's phone number. The next page is asked for with the last transaction of the page before (TDR-018).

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

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). Building it added the rule for long lists to [TDR-018](../../../TDRs/TDR-018-api-conventions.md), and moved the column for the failure reason here from [T013](../T013/task.md).

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| What does the customer's list show? | Own operations, including received transfers, with the other person's phone number, newest first, 20 at a time | 2026-12-31 |
| When is the column for the failure reason added? T013 planned it, but this task already has to show it | Now, in T008, with the three reasons of the docs. The database refuses a Failed transaction without a reason, and a reason on any other one | 2027-01-01 |
| How does the web app ask for the next 20? | By continuing after the last transaction it has, not with page numbers. A transfer that arrives in between then never causes a repeated or missing row | 2027-01-01 |

## Open questions

None.

## Verification

Run on 2027-01-01, on the developer's machine (Windows, SQL Server Express).

| Command or check | Result |
|---|---|
| All tests before any change | 395 passed, 0 failed, 0 skipped |
| The new tests before the code was written | All failed, as they should |
| `dotnet build EWallet.slnx -c Release` | Succeeded, 0 warnings |
| `dotnet test --solution EWallet.slnx -c Release --no-build` | 416 passed, 0 failed, 0 skipped |
| `dotnet ef migrations has-pending-model-changes` (Transactions) | No changes since the last migration |
| The Host started on a new, separate database, and called with `curl`. The money and a hold came from SQL | 22 transfers came as 20 and then 2, newest first. Balance 975.47, held 70.00, available 905.47. The sender saw "Sent", the recipient "Received", a stranger 404, the admin 403, no login 401 |
| The log of that run | No errors, no password, no phone number and no national ID number |
| Three protections broken on purpose in temporary copies | Their tests failed, as they should: only the own transactions, the ID that decides between equal times, the customer role |
| Test databases left after the runs | 0 |

| Criterion | Test (in `HistoryTests`, unless another class is named) | State |
|---|---|---|
| T008-AC-01 | `WalletTests.Shows_the_balance`, `WalletTests.Shows_an_empty_balance` | Passed |
| T008-AC-02 | `Hides_the_transactions_of_others` | Passed |
| T008-AC-03 | `Both_sides_see_a_transfer` | Passed |
| T008-AC-04 | `Pages`, `Next_page_only_if_there_is_more` | Passed |
| T008-AC-05 | `Empty_list` | Passed |
| T008-AC-06 | `Never_shows_a_national_id` | Passed |
| T008-AC-07 | `Only_for_customers`, `WalletTests.Balance_is_only_for_customers`, `ApiProtectionTests.Each_role_reaches_only_its_own_endpoints` | Passed |

Also tested: the status and the reason of top-ups and withdrawals, saved with SQL because no API makes them yet
(`Shows_the_status_and_the_reason`); an ID that isn't a GUID (`Refuses_a_wrong_id`); the database refuses a Failed transaction
without a reason, an unknown reason, and a reason on any other transaction (`TransferTests.Database_refuses_wrong_values`).

**The answers, for the web page (T010):**

- `GET /api/wallet`: `balanceMinor`, `heldMinor` and `availableMinor`.
- `GET /api/transactions/{id}`: `transactionId`, `type` (`TopUp`, `Withdrawal`, `Transfer`), `amountMinor`, `status`,
  `failureReason` (`DeclinedByBank`, `BankUnreachable`, `TechnicalError`), `direction` (`Sent`, `Received`), `otherPhoneNumber`,
  `createdAt` and `finishedAt`. What doesn't apply is null. 404 `not_found`.
- `GET /api/transactions`: `transactions`, with the same fields, and `next`. For the next page, send `next` as `?after=`. An
  `after` that isn't one of the customer's transactions gets 404 `not_found`.
- An ID that isn't a GUID gets 400 `bad_request`.

**For T013:** the column and the three reasons exist. A Failed transaction must be saved with its reason, and a correction to
Completed (T021) must clear it, or the database refuses the change. A branch still gets 403 on `GET /api/transactions/{id}`.

## Review

**Round 1, 2027-01-01:** all changed and new files, against the TDRs and the review checklist. A Release build gave 0
warnings, and all 416 tests passed. The app also ran on a separate database that was updated from the version of T007, with
200,000 made-up transactions.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Should fix | `Wallets/WalletService.cs:27` | The search for phone numbers loads whole wallet rows, and EF Core keeps and tracks them. Only the ID and the phone number are needed, and nothing is changed. | Checklist, .NET: read-only queries use `AsNoTracking` or a projection | Select only the ID and the phone number | Fixed |
| 2 | Should fix | `HistoryTests.cs:38` | The test of the time compares it with the computer's clock, give or take 1 minute. A time that is wrong by 50 seconds passes, and a test that stops for more than a minute fails. | Checklist, tests: not dependent on the real clock | Read the app's own clock just before and just after the transfer, and check that the time is between them | Fixed |
| 3 | Optional | `T021/task.md`, How 1 | The database now wants a reason on every Failed transaction and none on a Completed one. The plan of T021, which changes one into the other, doesn't say so, nor which reason a transaction gets when the bank changes it to Failed. | `CK_Transactions_FailureReason` | Add it to the plan of T021: Completed clears the reason, and Failed gets "declined by the bank" | Fixed |

Checked, with nothing to report: every criterion; the wallet comes from the login; only own transactions, also through `after`; the
roles; module references, `internal` types and schemas; amounts are `long`; no new package, and none known to be vulnerable; the
migration, also with a transaction saved before it. Tried and fine: 30 pages in a row gave 600 different transactions; an empty,
repeated or broken `after` (400); the answers are never kept in a cache; the list of a small wallet read 60 pages of a table of
2,458. The parts about the bank and Next.js don't apply to this task.

**Round 2, 2027-01-01, after the fixes:** the owner chose to fix all three, and decided that a transaction that the bank changes to
Failed gets the reason "declined by the bank" ([T021](../T021/task.md)). A Release build gave 0 warnings, and all 416 tests passed.
All of the code was reviewed again. **No new findings.** The line numbers above are from before the fixes.
