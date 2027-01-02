# T025: A cleanup error never hides a lost connection

- **Status:** Done
- **Open questions:** 0
- **Date:** 2027-01-02
- **Depends on:** [T002](../T002/task.md)
- **Docs:** [TDR-009 §8](../../../TDRs/TDR-009-retry-and-fault-tolerance.md), [TDR-012](../../../TDRs/TDR-012-data-access-ef-core.md), [TDR-006](../../../TDRs/TDR-006-idempotency-and-concurrency.md), [TDR-015](../../../TDRs/TDR-015-testing-tools.md), [architecture §8](../../../engineering/architecture.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

When the connection to the database breaks during a unit of work, cleaning up the broken transaction can fail too. Today that second error replaces the first one, and the unit of work can't react to what really happened. After this task, an error while cleaning up never hides anything: the work is tried again when it should be, and the caller hears the real result.

**Not in this task:** trying a commit again when its result is unknown, which stays forbidden; the bank simulator, which doesn't use the unit of work (TDR-012); any change to the database, the API or the web app.

## Why

- After a short database problem, the whole unit of work must run again (TDR-009 §8). With this bug, it sometimes doesn't, and the customer gets an error.
- After an unknown commit result, the caller must check what was saved. With this bug, a transfer could answer 500 although the money was sent, because `Transfers` never sees the `CommitResultUnknownException` (T007, review finding 1). This second case was found by reading the code. The test of AC-07 proved it before the fix: the money was sent, and the answer was 500.
- The test `UnitOfWorkTests.Retries_after_a_lost_connection` fails sometimes because of it. On 2027-01-02 it stopped the first deployment of T010 and of T011. Both passed when they were run again.

## How

1. `Shared`, `UnitOfWork.RunOnceAsync`: an error while cleaning up, of the transaction or of a DbContext that joined it, never leaves the unit of work. If another error came first, that one leaves. If everything was saved, the unit of work succeeded.
2. Each cleanup error is written to the log as a warning, so it isn't lost.
3. **Ignoring the error isn't enough.** EF Core 10.0.16 first marks its transaction as disposed and then disposes the one of the database. When that throws, it skips the step that forgets the transaction ([source](https://github.com/dotnet/efcore/blob/v10.0.16/src/EFCore.Relational/Storage/RelationalTransaction.cs#L554)). If the connection still looks open, the next attempt in the same scope is then refused, because a transaction seems to be open. If it is already closed, EF Core forgets the transaction when it opens it again. So after a failed cleanup, every DbContext of the scope must forget the transaction, and the next attempt must get a working connection.
4. One DbContext that can't be cleaned up doesn't stop the cleanup of the others.
5. The tests make the cleanup fail **every time**, and not by chance. The broken connection alone isn't enough for that: whether the cleanup notices it depends on the moment. The failing cleanup must leave EF Core in the state of step 3. The existing tests with a really broken connection stay as they are.
6. The comments of `UnitOfWork` and `CommitResultUnknownException` say what TDR-009 §8 says now.

## Acceptance criteria

In each one, the cleanup of the transaction fails.

| ID | Criterion | From | Test type |
|---|---|---|---|
| T025-AC-01 | The connection is lost in the middle of the work: the whole work runs again in the same scope, and everything is saved once. | TDR-009 §8 | Integration |
| T025-AC-02 | The connection is lost during the commit: the caller gets `CommitResultUnknownException`, and the work isn't run again. | TDR-009 §8 | Integration |
| T025-AC-03 | The work itself fails, for example with not enough balance: the caller gets that error, nothing is saved, and the work isn't run again. | TDR-009 §8 | Integration |
| T025-AC-04 | Everything was saved: the caller gets no error, and the work isn't run again. | TDR-009 §8 | Integration |
| T025-AC-05 | In each of these cases, the cleanup error is in the log as a warning. | TDR-009 §8 | Integration |
| T025-AC-06 | After each of these cases, the same scope can run another unit of work that saves with all its DbContexts. This is also so when the cleanup of a DbContext that joined the transaction is what failed. | TDR-012 | Integration |
| T025-AC-07 | The answer to the commit of a transfer is lost: the customer still hears that the money was sent, there is one transfer, and the ledger total is 0. | T007-AC-01, AC-P2P-06, AC-GEN-06 | Integration |

Without the fix, every one of these tests fails, and in every run, not only sometimes.

## Doc changes

Made while planning (2027-01-02), with the owner's approval:

- [TDR-009 §8](../../../TDRs/TDR-009-retry-and-fault-tolerance.md): three rules about a lost connection, an unknown commit result, and an error while cleaning up.
- [Architecture §8](../../../engineering/architecture.md): one row in the table of failures.
- [Plan](../README.md): this task, above T012.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| When is the bug fixed? | Before T012, as its own task | 2027-01-02 |
| After an unknown commit, only a transfer checks what was saved. Change the documents or the code? (review) | The documents: an operation with money checks. Any other answers with an error and is safe to repeat | 2027-01-02 |
| Everything was saved, and only the cleanup fails. What does the caller hear? | It counts as success. The cleanup error is logged as a warning, also when another error came first | 2027-01-02 |
| May TDR-009 §8 and the architecture say how a lost connection is handled? | Yes | 2027-01-02 |

## Open questions

None.

## Verification

Run on 2027-01-02, on the developer's machine (Windows, SQL Server Express).

| Command or check | Result |
|---|---|
| All tests before any change | .NET: 500 passed. Web: 135 passed. 0 failed, 0 skipped. The web app isn't changed by this task |
| The 13 new tests before the fix | All failed, as they should, with the cleanup error in place of the real one |
| `dotnet build EWallet.slnx -c Release` | Succeeded, 0 warnings |
| `dotnet test --solution EWallet.slnx -c Release --no-build` | 513 passed, 0 failed, 0 skipped |
| `UnitOfWorkTests`, which also end real connections, repeated | 25 runs passed with the first version of the fix, and 5 with the finished one |
| Parts of the fix broken on purpose in temporary copies | The tests failed, as they should: the error only ignored, the transaction not forgotten, the connection not closed, the error not logged, the error leaving the unit of work |
| Test databases left after the runs | 0 |

| Criterion | Test (in `UnitOfWorkTests`, unless another class is named) | State |
|---|---|---|
| T025-AC-01 | `Failed_cleanup_does_not_stop_the_retry` | Passed |
| T025-AC-02 | `Failed_cleanup_does_not_hide_a_lost_commit` | Passed |
| T025-AC-03 | `Failed_cleanup_does_not_hide_the_error_of_the_work` | Passed |
| T025-AC-04 | `Failed_cleanup_after_saving_is_a_success` | Passed |
| T025-AC-05, T025-AC-06 | The end of each test above (`AssertOnlyLoggedAsync`) | Passed |
| T025-AC-07 | `TransferTests.Lost_answer_and_failed_cleanup` | Passed |

Each test runs with a failed cleanup of the transaction itself, and of a DbContext that joined it. AC-01 is also tested with a connection that
is still open, and AC-02 with a commit that was saved and one that wasn't.

**How the cleanup fails in the tests:** `FailingCleanup` replaces the part of EF Core that creates transactions, for the test databases only. It leaves the
transaction open, for EF Core and for the database, which is the worst case.

**Only GitHub can show the rest:** the original failure happened there, on Linux. It was never seen on this machine, so `Retries_after_a_lost_connection`
passing here proves little. The new tests don't depend on that moment.

**Also fixed, in the tests only:** after a test ended a connection of the app, its own check query could get the dead connection from the shared pool
and fail by chance. The queries of `TestDatabase` have their own connections now.

## Review

**Round 1, 2027-01-02:** all changed and new files, and every caller of the unit of work, against the TDRs and the review checklist. A Release
build gave 0 warnings, and all 513 .NET tests passed.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Should fix | `tests/Integration.Tests/FailingCleanup.cs:50`, `RunningApp.cs:22` | `RunningApp` adds the helper to every app, so the integration tests no longer use EF Core's own transaction for SQL Server, but a copy of its behavior written for one test. If EF Core changes its own, no test notices. | TDR-015: integration tests use the real thing | Build the helper on EF Core's own `SqlServerTransaction`. Without a request to fail, it then does exactly what the app does | Fixed |
| 2 | Should fix | `docs/TDRs/TDR-009-retry-and-fault-tolerance.md:73`, `docs/engineering/architecture.md:327` | They say that after an unknown commit the caller checks what was saved. Only `Transfers` does. Tried: a sign-up whose commit answer is lost answers 500, although the account exists, and the next try says that the number is used. | Docs match the code | Option A: say that this is so when money moves, and that everything else answers with an error and is safe to repeat. Option B: a new task that makes the sign-up and the branches check too | Fixed |
| 3 | Optional | `src/Shared/UnitOfWork.cs:56` | The comment says that nothing was saved. After an unknown commit, nobody knows. | TDR-009 §8 | Correct the comment | Fixed |

Checked, with nothing else to report: every criterion; no path lets a cleanup error out; the cleanup also runs when the request was cancelled; the
contexts that joined are cleaned up before the one that owns the transaction; a commit is never tried again; the log has no personal data;
`UnitOfWork` is the only place that opens a transaction; every caller of it; no new package, and none known to be vulnerable. The parts about endpoints,
the bank and Next.js don't apply to this task.

**Round 2, 2027-01-02, after the fixes:** the owner chose to fix all three, and option A for number 2. A Release build gave 0 warnings, and all 513 .NET
tests passed. With the old `UnitOfWork`, exactly the 13 new tests failed. All of the code was reviewed again. **No new findings.** The line numbers
above are from before the fixes.
