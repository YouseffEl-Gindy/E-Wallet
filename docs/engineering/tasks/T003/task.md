# T003: Ledger holds and available balance

- **Status:** Done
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

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The review added one sentence to [TDR-005](../../../TDRs/TDR-005-double-entry-ledger.md).

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| How many holds can a transaction have? (from the review) | At most one, also after it is closed. Added to TDR-005 | 2027-01-01 |

## Open questions

None.

## Verification

Run on 2027-01-01, on the developer's machine (Windows, SQL Server Express). The build and the full test run are from after
the fixes of the review.

| Command or check | Result |
|---|---|
| All tests before any change | 115 passed, 0 failed, 0 skipped |
| The new tests before the code was written | 45 failed, as they should |
| `dotnet build EWallet.slnx -c Release` | Succeeded, 0 warnings |
| `dotnet test --solution EWallet.slnx -c Release --no-build` | 164 passed, 0 failed, 0 skipped |
| The tests with requests at the same moment, 6 more times | All passed every time |
| `dotnet ef migrations has-pending-model-changes` (Ledger) | No changes since the last migration |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages |
| The Host started on a database of T002 that has a wallet with 50 EGP | Upgraded it and kept the balances, with 0 held; `/health` answered `Healthy` |
| A held amount above the balance, written with plain SQL | Refused by `CK_Accounts_Available` |
| The migration undone and applied again | Works in both directions |
| Five protections broken on purpose, in a temporary copy | Their tests failed, as they should: no row lock (AC-07, AC-08), no lock order (AC-08), a capture that doesn't lock the bank account first (`Captures_and_top_ups_finish`), no check that the hold is active (AC-05), held money ignored (AC-02, AC-06, AC-07) |
| Test databases left after the runs | 0 |

| Criterion | Test | State |
|---|---|---|
| T003-AC-01 | `HoldTests.Hold_lowers_the_available_balance` | Passed |
| T003-AC-02 | `HoldTests.Hold_up_to_the_available_balance`, `AccountTests.Customer_spends_only_what_is_available` | Passed |
| T003-AC-03 | `HoldTests.Capture_takes_the_money` | Passed |
| T003-AC-04 | `HoldTests.Release_gives_the_money_back` | Passed |
| T003-AC-05 | `HoldTests.Closed_hold_stays_closed`, `Hold_is_closed_once_at_the_same_moment` | Passed |
| T003-AC-06 | `HoldTests.Debit_up_to_the_available_balance`, `Refused_debit_leaves_nothing_behind` | Passed |
| T003-AC-07 | `HoldTests.Same_money_is_never_used_twice` (two holds, a hold and a debit, two debits) | Passed |
| T003-AC-08 | `HoldTests.Transfers_in_both_directions_finish` | Passed |
| T003-AC-09 | `HoldTests.Database_refuses_bad_rows` | Passed |
| T003-AC-10 | `HoldTests.Held_amount_is_the_sum_of_the_active_holds` | Passed |

Also tested: captures and top-ups of one wallet at the same moment don't deadlock (`Captures_and_top_ups_finish`); a
failure later in the same unit of work saves nothing of a hold (`Failure_later_saves_nothing`); a hold is refused outside
a unit of work, without an amount above 0, and on an account that isn't a customer's.

**How a refusal looks to other modules:** `PostAsync` and `PlaceHoldAsync` throw `InsufficientFundsException`, before
anything is changed. T007 and T016 turn it into the 422 answer.

**Changed in an old test:** `GetBalanceAsync` now returns the balance, the held and the available amount together, so one
helper in `LedgerTests` reads the balance from that result. What those tests check is the same.

**Not covered here:** nothing in the API can place a hold yet, so this can't be tried by hand before T007 and T016.

## Review

**Round 1, 2027-01-01:** all changed and new files, against the TDRs and the review checklist. A Release build gave 0
warnings, and all 160 tests passed. **No "Must fix" findings.**

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Should fix | `Ledger/LedgerService.cs:57` | A second hold for the same transaction fails with EF Core's own `DbUpdateException`, which doesn't say what is wrong. Nothing is saved, but another module would have to know the database error. The contract doesn't name this case, and no test places a second hold through the module. | Checklist "Abstraction leakage" | Check for it first, and throw a clear `InvalidOperationException`, on the contract too, with a test | Fixed |
| 2 | Should fix | `docs/TDRs/TDR-005` | "A transaction has at most one hold" was decided in the code only. T016 and T021 read the TDR and wouldn't know it. | Docs match the code | Add it to the "Hold record" row, if the owner approves | Fixed |

Checked, with nothing to report: every debit and hold is checked under the row lock, lowest account ID first; a capture
locks the bank account before the wallet; `BIGINT` everywhere; balanced and unchanged entries; module references and
`internal` types; no new packages and no vulnerable ones; parameters in the raw SQL; async code and cancellation; the
migration in both directions. Two doubts were tested and are fine: the ledger tests also pass with
`READ_COMMITTED_SNAPSHOT` on, as on Azure; and closing one hold doesn't wait for another one, even in an almost empty
table. The parts about endpoints, the bank and Next.js don't apply to this task.

**Round 2, 2027-01-01, after the fixes:** the owner asked to fix both. 0 warnings, all 164 tests passed. The 4 new tests for
finding 1 (`Refuses_a_second_hold`, `Refuses_a_second_hold_at_the_same_moment`) failed before the fix and pass now. All of
the code was reviewed again, and the package check, the tests with requests at the same moment (6 times) and the
`READ_COMMITTED_SNAPSHOT` run were repeated. The migration and the closing of a hold didn't change, so their own checks
weren't. **No new findings.** The line number above is from before the fix.
