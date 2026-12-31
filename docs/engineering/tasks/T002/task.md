# T002: Ledger accounts and balanced entries

- **Status:** Planned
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
3. Ledger tables: `Accounts` (kind, balance), `JournalEntries` (linked to one wallet transaction), `EntryLines` (account, debit or credit, amount). The migration also creates the single company bank account.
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

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

None of its own. The PRDs and TDRs above already decide everything.

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
