# TDR-002: SQL Server as the Database

- **Status:** Accepted
- **Date:** 2026-12-18
- **Related:** [TDR-005](TDR-005-double-entry-ledger.md), [TDR-006](TDR-006-idempotency-and-concurrency.md), [TDR-007](TDR-007-transactional-outbox.md), [TDR-012](TDR-012-data-access-ef-core.md)

## Context

A wallet needs a database with strong ACID transactions: a money movement, its ledger entries and its outbox message
must be saved all together or not at all.

## Decision

| Detail | Decision | Tag |
|---|---|---|
| Database engine | **SQL Server** | Agreed |
| Databases | **One database**. The bank simulator has its own schema in it, `bank_simulator`, which no wallet module may use (changed on 2026-12-31, see [TDR-017](TDR-017-bank-simulator-inside-the-wallet-app.md)). | Agreed |
| Module separation inside the wallet DB | **One schema per module** (e.g. `identity`, `wallets`, `transactions`, `ledger`, `bank`, `reconciliation`). A module only reads and writes its own schema. | Agreed ([TDR-003](TDR-003-modular-monolith.md)) |
| Cross-module foreign keys | None. Modules refer to each other's data by ID only, so module boundaries stay clean. | Agreed |
| SQL Server features we rely on | Transactions (all-or-nothing writes), **unique indexes** (idempotency keys, see [TDR-006](TDR-006-idempotency-and-concurrency.md)), `CHECK` constraints (available balance never negative, see [TDR-005](TDR-005-double-entry-ledger.md)), row locks. | Agreed |
| Money column type | `BIGINT` (see [TDR-004](TDR-004-money-as-integer-minor-units.md)). | Accepted |
| Local development | SQL Server is installed locally on the developer's machine (Express edition), and managed with SQL Server Management Studio (SSMS). SSMS is only the tool to look at the data; the SQL Server service is what runs the database. | Agreed |

## Consequences

- The outbox, ledger and transaction rows live in the same database, so one database transaction can make them
  consistent; no distributed transactions are needed.
- Important rules (no duplicate keys, no spending beyond the available balance) are guaranteed by the database
  itself, even if application code has a bug or two requests race.

## Alternatives considered

None for the engine: chosen by the owner. For separation: *one database per module* was rejected for now, because it
would prevent the single atomic transaction we need across Transactions, Ledger and Outbox.
