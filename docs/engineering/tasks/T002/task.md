# T002: Ledger accounts and balanced entries

- **Status:** Done
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T001](../T001/task.md)
- **Docs:** [TDR-004](../../../TDRs/TDR-004-money-as-integer-minor-units.md), [TDR-005](../../../TDRs/TDR-005-double-entry-ledger.md), [TDR-009](../../../TDRs/TDR-009-retry-and-fault-tolerance.md), [TDR-012](../../../TDRs/TDR-012-data-access-ef-core.md), [PRD-001](../../../PRDs/PRD-001-e-wallet-overview.md), [architecture](../../../engineering/architecture.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

The Ledger module can create accounts and record money movements. Every movement is a **journal entry** whose debits equal its credits, so the ledger total is always 0. The company's bank account exists from the start.

Two small building blocks in `Shared` come with it, because this is the first task that needs them: the `Money` type, and the **unit of work** that lets several modules save together in one database transaction.

**Not in this task:** holds, the available balance and the lock for debits (T003); any address in the API; reconciliation corrections (T021).

## Why

Every operation ends in the ledger. It is the system of record (BR-07), so it comes first and is proven alone.

## How

1. `Shared`: a `Money` type that wraps a `long` and does the formatting (TDR-004). Contracts projects may not reference `Shared` (decided in the review of T001), so amounts cross module borders as `long amountMinor`.
2. `Shared`: a unit of work that opens one connection and one transaction, and hands them to each module's DbContext in the same scope. The whole unit runs inside the SQL Server retrying execution strategy (TDR-012, TDR-009 §8).
3. Ledger tables: `Accounts` (kind, balance), `JournalEntries` (linked to one wallet transaction by its GUID, with the UTC time it was posted), `EntryLines` (account, debit or credit, amount). The migration also creates the single company bank account.
4. Ledger contract: create a customer wallet account, post a journal entry, get a balance. Posting updates the account balances in the same database transaction, and refuses an entry that isn't balanced.
5. Record the proof of T001-AC-12, AC-13 and AC-14 in T001's task file. They could only be checked after its merge.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T002-AC-01 | 10005 is shown as "100.05", 100 as "1.00" and 5 as "0.05". | AC-GEN-01 | Unit |
| T002-AC-02 | No project uses `float`, `double` or `decimal` for money. A test fails if one appears. | AC-GEN-01 | Unit |
| T002-AC-03 | An entry whose debits and credits differ is refused, and nothing is saved. | TDR-005 | Integration |
| T002-AC-04 | An entry of 100 EGP (debit company bank account, credit customer wallet) raises both balances by 10000, and the ledger total is 0. | AC-GEN-06 | Integration |
| T002-AC-05 | After several entries, each account's balance equals the balance worked out again from its entry lines. | TDR-005 | Integration |
| T002-AC-06 | When two DbContexts write in one unit of work and the second one fails, nothing from the first is saved. | TDR-012 | Integration |
| T002-AC-07 | Two entries posted to the same account at the same moment are both counted. | TDR-006 | Integration |
| T002-AC-08 | There is exactly one company bank account, also after the app starts a second time. | TDR-005 | Integration |
| T002-AC-09 | Changing or deleting a saved entry or entry line through the module is refused. | BR-07 | Integration |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The review of this task added the decisions below to [TDR-005](../../../TDRs/TDR-005-double-entry-ledger.md) and [T007](../T007/task.md).

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| What type is a wallet transaction's ID? T007 creates that table, but journal entries already point to it | GUID, made by our code before saving | 2026-12-31 |
| Does a journal entry store when it was posted? | Yes, in UTC (`PostedAt`) | 2026-12-31 |
| Two T001 tests expect exactly the tables and migrations of T001. May they change? | Yes. They check only the migrations history tables, and that a second start changes nothing | 2026-12-31 |
| How is a change to a saved entry stopped when it skips `SaveChanges`? | A database trigger on `JournalEntries` and `EntryLines` refuses it | 2026-12-31 |

## Open questions

None.

## Verification

Run on 2026-12-31, on the developer's machine (Windows, SQL Server Express). The build and test results are from after the
fixes of the review.

| Command or check | Result |
|---|---|
| All tests before any change | 38 passed, 0 failed, 0 skipped |
| `dotnet build EWallet.slnx -c Release` | Succeeded, 0 warnings |
| `dotnet test --solution EWallet.slnx -c Release --no-build` | 115 passed, 0 failed, 0 skipped |
| `dotnet ef migrations has-pending-model-changes` (Ledger) | No changes since the last migration |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages |
| The Host started on a database that didn't exist | Created it with the three ledger tables and one company bank account; `/health` answered `Healthy` |
| Six protections broken on purpose, in a temporary copy | Their tests failed, as they should (AC-03, AC-07, AC-09, lost commit, failed unit, entry outside a unit) |
| The trigger migration undone and applied again; a saved entry deleted with plain SQL | Works in both directions; the delete was refused |
| Test databases left after the runs | 0 |

| Criterion | Test | State |
|---|---|---|
| T002-AC-01 | `MoneyTests.Shows_pounds_and_piasters` | Passed |
| T002-AC-02 | `NoFractionsTests.Source_code_has_no_fractions`, `Fraction_is_found`, `Whole_number_is_allowed` | Passed |
| T002-AC-03 | `LedgerTests.Refuses_an_unbalanced_entry`, `Refuses_an_unknown_account` | Passed |
| T002-AC-04 | `LedgerTests.Entry_raises_both_balances` | Passed |
| T002-AC-05 | `LedgerTests.Balances_match_the_entry_lines` | Passed |
| T002-AC-06 | `UnitOfWorkTests.Failure_in_the_second_saves_nothing_from_the_first`, `Saves_both` | Passed |
| T002-AC-07 | `LedgerTests.Counts_entries_posted_at_the_same_moment` | Passed |
| T002-AC-08 | `LedgerTests.One_company_bank_account_after_a_second_start` | Passed |
| T002-AC-09 | `LedgerTests.Refuses_to_change_history`, `Database_refuses_to_change_history`, `Idempotent_script_creates_the_triggers` | Passed |

Also tested: the whole unit of work runs again after a short database problem (`Retries_the_whole_unit`); it does **not**
run again when the answer to the commit is lost, because that could move money twice (`Does_not_retry_a_lost_commit`);
and the database itself refuses bad ledger rows (`Database_refuses_bad_rows`).

**Not covered here, on purpose:** nothing yet stops a debit from taking a wallet below 0, or two debits from spending the
same money. That is T003, and no address in the API can post an entry before it.

**Fixed after a first code review,** each with a test that failed before the fix:

- A unit of work refuses to start with unsaved changes, and reads current rows instead of ones loaded earlier
  (`Refuses_to_start_with_unsaved_changes`, `Work_reads_current_rows`).
- A connection lost in the middle now makes the whole unit run again (`Retries_after_a_lost_connection`).
- A database trigger refuses every change to a saved entry or line, also one that skips `SaveChanges`
  (`Database_refuses_to_change_history`).

**Known limit of AC-09:** someone with the right to change the tables themselves can still switch the trigger off.

**CI:** the pull request runs the same build and tests, and can't be merged without them.

## Review

Reviewed on 2026-12-31: all changed and new files, against the TDRs and the review checklist. A Release build gave 0
warnings, and all 97 tests passed. **No "Must fix" findings.** Four problems found in two earlier passes were already
fixed: the three listed under Verification, and a wait in `Retries_after_a_lost_connection` that could hang.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Should fix | `Ledger/Migrations/20261231115332_RefuseHistoryChanges.cs:17` | An idempotent migration script creates no triggers, but still marks the migration as applied. The history would be unprotected, and nobody would notice. Tried on a real database. Today's way, applying at startup, works. | BR-07, TDR-012 (a separate deployment step later) | Wrap the statement in `EXEC(N'...')` | Fixed |
| 2 | Should fix | `Ledger/LedgerDbContext.cs:30` | The database accepts an account with a kind that doesn't exist (0 was accepted). It is then treated as a customer wallet. | TDR-005, architecture P7 | A `CHECK` constraint that allows only 1 and 2 | Fixed |
| 3 | Should fix | `tests/Shared.Tests/NoFractionsTests.cs:49-52` | The test misses some fractions: `.5`, `1e3`, `System.Single`, `Half`, and the SQL types `numeric`, `money` and `real`. | T002-AC-02, TDR-004 | Add them to the patterns and to the test cases | Fixed |
| 4 | Should fix | `Ledger/LedgerService.cs:42` | The balance of an unknown account fails with the library's text "Sequence contains no elements", without the account. `PostAsync` names it. | Checklist "Abstraction leakage" | The same clear error, on the contract too, with a test | Fixed |
| 5 | Should fix | `Shared/UnitOfWork.cs:81` | "Maybe saved" and "not saved" look the same to a caller: both are an `InvalidOperationException`. After a lost commit, a customer could be told that nothing happened and send the money again. | TDR-009 §8 | An own exception type for an unknown commit result | Fixed |
| 6 | Should fix | `docs/TDRs/TDR-005`, `docs/engineering/tasks/T007/task.md` | The GUID, `PostedAt` and the triggers are only in this file. T007 could choose another ID type, and a later migration that updates entry lines would be refused. | Docs match the code | One addition to each file, if the owner approves | Fixed |
| 7 | Optional | `Shared/UnitOfWork.cs:13`, `Shared/ModuleDatabase.cs:13` | The comments leave out three things: an object loaded before the unit isn't saved when it is changed inside it; the DbContexts of one scope can't be used in parallel; error 0 is also used for other severe errors. | Clear contract | Add them to the comments | Fixed |
| 8 | Optional | `Shared/ModuleDatabase.cs:25` | A module registered with a different connection string silently uses the first one. | Errors aren't swallowed | Refuse a second, different string | Fixed |
| 9 | Optional | `tests/Integration.Tests/RunningApp.cs:22`, `UnitOfWorkTests.cs` (`Tables`) | When SQL Server is stopped, the cleanup adds a `NullReferenceException` to the real error. | Clear test errors | Clean up only what was created | Fixed |
| 10 | Optional | `docs/engineering/tasks/T001/task.md:150-151` | Two rows still say "CI not run yet", but a sentence below says that everything was checked. | Docs match | Update both rows with the CI result | Fixed |

Checked, with nothing to report: balanced entries, `BIGINT` everywhere, the account order that avoids deadlocks (the
updates run in a loop on purpose, TDR-006), one transaction for all modules, module references and `internal` types, no
foreign keys to other modules, no new packages and no vulnerable ones, async code, `TimeProvider`, secrets. The two changed
T001 tests were approved by the owner. The parts about endpoints, the bank and Next.js don't apply to this task.

**After the fixes:** the owner asked to fix all ten. 0 warnings, 115 tests passed. The new tests for findings 1 to 5, 8 and 9
failed before the fix and pass now. Finding 2 added a third ledger migration, `LimitAccountKinds`. The line numbers above are
from before the fixes.
