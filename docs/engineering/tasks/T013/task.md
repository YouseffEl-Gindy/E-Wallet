# T013: Top-up

- **Status:** Done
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

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). Building it wrote down the rule about the branch in [TDR-013](../../../TDRs/TDR-013-authentication-and-authorization.md).

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| Two older tests check the old behavior: a branch gets 403 for one transaction (T008-AC-07), and the list of addresses each role can reach. May they change? | Yes. A branch now gets 404 for an operation that isn't its own, and still 403 for the list. It reaches two more addresses: `POST /api/top-ups` and `GET /api/transactions/{id}` | 2027-01-02 |
| Does the database itself refuse a top-up or withdrawal without a branch, and a transfer with one? | Yes, like the rules for the recipient and the failure reason. Tests that write rows directly give a branch ID too | 2027-01-02 |

## Open questions

None.

## Verification

Run on 2027-01-02, on the developer's machine (Windows, SQL Server Express).

| Command or check | Result |
|---|---|
| All tests before any change | .NET: 551 passed. Web: 135 passed. 0 failed, 0 skipped |
| The new integration tests before the code was written | All 48 failed, as they should |
| `dotnet build EWallet.slnx -c Release` | Succeeded, 0 warnings |
| All tests at the end, also after the review, one run per test project | .NET: 606 passed. Web: 135 passed. 0 failed, 0 skipped. The web app isn't changed by this task |
| `TopUpTests` and `TransferTests` on databases with `READ_COMMITTED_SNAPSHOT`, like Azure | 95 passed |
| `dotnet ef migrations has-pending-model-changes` (BankIntegration, Transactions) | No changes since the last migration |
| Seven protections broken on purpose in a temporary copy | The tests failed each time, as they should: only a Pending transaction is finished, a branch sees only its own operations, an unknown commit is checked, the same key at the same moment, the outbox needs a unit of work, a saved bank reference is kept, only branches make top-ups |
| The app on a new, separate database, called like the web app does it | A top-up answered 202 Pending, and the same request again 409. The branch and the customer saw it, another branch got 404. The balance stayed 0. 0.99 EGP got 400, an unknown number 404, a customer 403. No error or warning in the log |
| Test databases left after the runs | 0 |

| Criterion | Test (in `TopUpTests`, unless another class is named) | State |
|---|---|---|
| T013-AC-01 | `Is_accepted` | Passed |
| T013-AC-02 | `Pending_money_isnt_in_the_wallet` | Passed |
| T013-AC-03 | `Approved` | Passed |
| T013-AC-04 | `Failed` | Passed |
| T013-AC-05 | `Later_result_changes_nothing`, `Results_at_the_same_moment` | Passed |
| T013-AC-06 | `Refuses_a_number_without_a_wallet` | Passed |
| T013-AC-07 | `Is_accepted`, `Shows_the_branch` | Passed |
| T013-AC-08 | `Failed_outbox_saves_nothing` | Passed |
| T013-AC-09 | `Refuses_a_repeated_key`, `Same_request_at_the_same_moment` | Passed |
| T013-AC-10 | `Amount_limits`, `TopUpRequestTests` | Passed |
| T013-AC-11 | `Only_for_branches`, `ApiProtectionTests.Each_role_reaches_only_its_own_endpoints` | Passed |
| T013-AC-12 | `Hides_the_operations_of_others`, `HistoryTests.Only_for_customers` | Passed |

Also tested: a connection that breaks just before or just after the commit; a result that the ledger can't save leaves the top-up Pending;
top-ups and transfers of the same wallets at the same moment, without a deadlock; a disabled branch; the database refuses wrong values.

**No new setting** is needed in Azure.

**For the next tasks:**

- T014: the worker calls `ITransactions.ApplyBankResultAsync` inside its own unit of work, together with marking the message as Sent. Top-ups that were
  made on the demo before T014 are still in the outbox, so the worker sends them when it starts.
- T015: the same method answers `UnknownTransaction` for a reference that we don't know, and `AlreadyFinished` when nothing was changed.
- T016: `NewTransactions.SaveAsync` saves a transaction once per key, with whatever belongs to it. `OperationAnswers` has the HTTP answers.
  `ApplyBankResultAsync` refuses a Pending withdrawal until T016 adds it.
- T018: a top-up answers 202 with `transactionId` and `status`. The branch asks for the status at `GET /api/transactions/{id}`.

## Review

**Round 1, 2027-01-02:** all changed and new files, against the TDRs and the review checklist. A Release build from scratch gave 0 warnings, and all
606 .NET tests and 135 web tests passed. Strange requests and many operations at once were tried in a temporary copy. No Must fix and no Should fix.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Optional | `TopUpTests.cs:201` | The test of top-ups and transfers at the same moment only checks the result. After a deadlock, the unit of work quietly runs again, so the test would pass anyway. There is none now: 30 results and 30 other operations at once needed no second try. | TDR-006, deadlock avoidance; `HoldTests` counts the tries | Count the tries of the bank results, like `HoldTests` | Fixed |
| 2 | Optional | `ITransactions.cs:15` | The contract doesn't say two things that T014 and T015 must know: a bank reference of more than 100 characters is refused by the database, so the result isn't applied, and a Pending withdrawal is refused until T016. | The comment says less than the code does | Write both in the comment | Fixed |
| 3 | Optional | `architecture.md:161` | The list of what Wallets offers doesn't have the new "get a wallet by its ID". | Docs match the code | Add it | Fixed |

Checked, with nothing else to report: every criterion; the transaction and the outbox message are saved together or not at all; a result changes only a
Pending transaction, also at the same moment; the ledger total; amounts are `long`; the branch comes only from the login (a `branchId` in the request is
ignored); another branch's operation looks like one that doesn't exist; only branches make top-ups, with an antiforgery token; the key is checked before the
amount and is unique per wallet; only Contracts projects are referenced, and the new types are `internal`; both migrations match the code; transfers
behave as before; the changed older tests are the ones that the owner approved; no new package, and none known to be vulnerable. Strange requests (empty,
`null`, a list, broken JSON, too large numbers, other digits, a NUL character) get 400, never 500.

**Round 2, 2027-01-02, after the fixes:** the owner chose to fix all three. The test of finding 1 now has 12 operations at once and counts the tries. With
a random lock order in a temporary copy it counted 18 tries instead of 6, and failed. A Release build gave 0 warnings, and all 606 .NET tests and 135 web
tests passed. All of the code was reviewed again. **No new findings.** The line numbers above are from before the fixes.
