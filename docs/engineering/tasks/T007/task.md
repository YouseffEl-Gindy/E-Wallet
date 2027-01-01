# T007: P2P transfer

- **Status:** Done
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

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). Building it added the form of the key to [TDR-006](../../../TDRs/TDR-006-idempotency-and-concurrency.md) and the new error codes to [TDR-018](../../../TDRs/TDR-018-api-conventions.md).

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| Which idempotency keys are valid? | Only a GUID. Anything else gets 400. The same for top-up and withdraw later | 2027-01-01 |

## Open questions

None.

## Verification

Run on 2027-01-01, on the developer's machine (Windows, SQL Server Express). The build, the full test run and the
`READ_COMMITTED_SNAPSHOT` run are from after the fix of the review.

| Command or check | Result |
|---|---|
| All tests before any change | 336 passed, 0 failed, 0 skipped |
| The new integration tests before the code was written | All failed, as they should |
| `dotnet build EWallet.slnx -c Release` | Succeeded, 0 warnings |
| `dotnet test --solution EWallet.slnx -c Release --no-build` | 395 passed, 0 failed, 0 skipped |
| The transfer and hold tests with `READ_COMMITTED_SNAPSHOT` on, as on Azure | 84 passed, 0 failed |
| `dotnet ef migrations has-pending-model-changes` (Transactions) | No changes since the last migration |
| The Host started on a new, separate database, and called with `curl`. The sender got 100 EGP with SQL | 30.05 EGP sent (200), the same key 409, 69.96 of 69.95 EGP 422, to myself 422, no wallet 404, 0.99 EGP 400, no key 400. Of five identical requests in parallel, one got 200 and four 409. Both balances were right, the bank account didn't change, the ledger total was 0 |
| The log of that run | No errors, no password and no national ID number |
| Six protections broken on purpose in temporary copies | Their tests failed, as they should: the key checked first, sending to yourself, the upper limit, the transaction saved before the money moves, the ledger's row lock, the search for the first transaction after the database refused a key |
| Test databases left after the runs | 0 |

| Criterion | Test (in `TransferTests`, unless another class is named) | State |
|---|---|---|
| T007-AC-01 | `Moves_the_money`, `Lost_answer_after_saving` | Passed |
| T007-AC-02 | `Refuses_more_than_the_balance` | Passed |
| T007-AC-03 | `Refuses_the_own_number` | Passed |
| T007-AC-04 | `Refuses_a_number_without_a_wallet` | Passed |
| T007-AC-05 | `Held_money_cant_be_sent` | Passed |
| T007-AC-06 | `Refuses_a_repeated_key`, `Moves_the_money_once` | Passed |
| T007-AC-07 | `Rejected_key_can_be_used_again` | Passed |
| T007-AC-08 | `AmountLimitsTests.Limits`, `Amount_limits` | Passed |
| T007-AC-09 | `Refuses_a_missing_key` | Passed |
| T007-AC-10 | `Never_spends_the_same_money_twice` | Passed |
| T007-AC-11 | `Only_for_customers`, `ApiProtectionTests.Each_role_reaches_only_its_own_endpoints` | Passed |
| T007-AC-12 | `Failure_in_the_middle_saves_nothing`, `Lost_connection_before_saving` | Passed |

Also tested: two customers can use the same key (`Key_is_unique_per_wallet`); transfers in both directions at the same moment
(`Works_in_both_directions`); the order of the checks (`Checks_in_the_agreed_order`); an amount with a fraction
(`Refuses_a_fraction`); the rules of the table itself (`Database_refuses_wrong_values`). The requests "at the same moment" are
held back by a lock on the table until all of them wait for it, so these tests don't depend on luck.

**The answers, for the web page (T010):** `POST /api/transfers` takes `phoneNumber` and `amountMinor`, and the header
`Idempotency-Key` with a GUID.

- 200 with `transactionId` and `status`.
- 400 `invalid_input`, with `errors` for `phoneNumber`, `amountMinor` or `Idempotency-Key`. An amount that isn't a whole number
  gets `bad_request`.
- 404 `wallet_not_found`, 422 `insufficient_funds` or `transfer_to_self`.
- 409 `idempotency_key_used`, with the first transaction's `transactionId` and `transactionStatus`.

**If the connection to the database breaks during the commit,** the API looks up what was saved. If the money moved, the answer is
the normal 200. If not, or if the database still can't be reached, it is 500. After a 500, sending the same request with the
**same key** is always safe: it answers 409 if the money moved after all, and sends it if it didn't.

**For T013 and T016:** `AmountLimits` has the limits for all three operations, and the table already accepts their types and
statuses.

**Moved:** the names of the roles are now in `Identity.Contracts`, because other modules need them, and the text for a wrong phone
number is in `Shared`.

## Review

**Round 1, 2027-01-01:** all changed and new files, against the TDRs and the review checklist. A Release build gave 0
warnings, and all 393 tests passed. The connection to the database was also broken for real: in the middle of a transfer, and
just before and just after the commit.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Must fix | `Transactions/Transfers.cs:96` | When the connection breaks just after the commit, the money has moved, but the customer gets a 500. Someone who then starts a new transfer pays twice, because the page makes a new key for it. The unit of work throws `CommitResultUnknownException`, which says to check what was saved, and nothing checks it. No test covers it. | `CommitResultUnknownException`, AC-P2P-01 | After this error, look for the transaction: if it was saved, answer 200 Completed. If not, the answer stays 500, and the same key can be used again. Add a test for both | Fixed |

Checked, with nothing to report: the amounts are `long`; the entry balances; the available balance is checked under the row lock,
lowest account first; the transaction and the entry are in one unit of work; the sender comes from the login; module references,
`internal` types and schemas; the migration; no package known to be vulnerable. Tried and fine: a connection ended in the middle
of a transfer (it ran again, and the money moved once), two keys in one request (400), an amount written as the text `"1000"`
(accepted as the whole number), 1000.0 (400). On Azure, the same request at the same moment writes two error lines to the log
when the database refuses the second one. They contain no personal data, and the customer gets the right answer. The parts about
the bank and Next.js don't apply to this task.

**Round 2, 2027-01-01, after the fix:** the owner chose to fix it. 0 warnings, all 395 tests passed. The new test failed with a 500
before the fix and passes now. The test tool for a lost commit, from T002, now really ends the connection instead of pretending,
and the tests of T002 use it too. The transfer tests passed 3 more times. All of the code was reviewed again. **No new
findings.** The line number above is from before the fix.
