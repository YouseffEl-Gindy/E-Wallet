# T025: A cleanup error never hides a lost connection

- **Status:** Planned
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
- After an unknown commit result, the caller must check what was saved. With this bug, a transfer could answer 500 although the money was sent, because `Transfers` never sees the `CommitResultUnknownException` (T007, review finding 1). This second case was found by reading the code; it hasn't been seen yet.
- The test `UnitOfWorkTests.Retries_after_a_lost_connection` fails sometimes because of it. On 2027-01-02 it stopped the first deployment of T010 and of T011. Both passed when they were run again.

## How

1. `Shared`, `UnitOfWork.RunOnceAsync`: an error while cleaning up, of the transaction or of a DbContext that joined it, never leaves the unit of work. If another error came first, that one leaves. If everything was saved, the unit of work succeeded.
2. Each cleanup error is written to the log as a warning, so it isn't lost.
3. **Ignoring the error isn't enough.** EF Core 10.0.16 first marks its transaction as disposed and then disposes the one of the database. When that throws, it skips the step that forgets the transaction ([source](https://github.com/dotnet/efcore/blob/v10.0.16/src/EFCore.Relational/Storage/RelationalTransaction.cs#L554)). The next attempt in the same scope would then be refused, because a transaction seems to be open. So after a failed cleanup, every DbContext of the scope must forget the transaction, and the next attempt must get a working connection.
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
| Everything was saved, and only the cleanup fails. What does the caller hear? | It counts as success. The cleanup error is logged as a warning, also when another error came first | 2027-01-02 |
| May TDR-009 §8 and the architecture say how a lost connection is handled? | Yes | 2027-01-02 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
