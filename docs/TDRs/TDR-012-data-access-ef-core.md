# TDR-012: Data Access with EF Core, One DbContext per Module

- **Status:** Accepted
- **Date:** 2026-12-18
- **Related:** [TDR-002](TDR-002-sql-server.md), [TDR-003](TDR-003-modular-monolith.md), [TDR-007](TDR-007-transactional-outbox.md)

## Context

The modules need database access (SQL Server). The owner's personal conventions name **Entity Framework Core** as the
default for .NET backends; the owner approved it for this project on 2026-12-27.

## Decision (Agreed)

| Detail | Decision |
|---|---|
| Library | **EF Core** with the SQL Server provider. |
| One DbContext per module | Each module has its own DbContext, mapped only to its own schema. A module can't accidentally query another module's tables. |
| Migrations | Each module has its own migrations, with its own migrations history table in its schema. |
| Applying migrations | **Automatically when the app starts**, locally and when deployed. This is safe because only one copy of the app runs. The app's database login therefore needs permission to change tables. If several copies ever run, or for real production use, move this to a separate step in the deployment. |
| Cross-module atomic writes | One business operation that writes in several modules (e.g. withdraw: Transactions + Ledger + BankIntegration outbox) uses **one shared `DbConnection` and one `DbTransaction`** for the request. EF Core supports this: the contexts must share both the connection and the transaction (`Database.UseTransaction`). A small unit-of-work component in `Shared` opens the connection/transaction and hands it to each module's DbContext in the same DI scope. |
| Locks and special SQL | Where EF's LINQ can't express what we need (update lock on the wallet's ledger account row, conditional status update "only if still Pending", claiming outbox rows), a small raw SQL statement is used inside the owning module only. |
| Execution strategy | SQL Server retrying execution strategy; each unit of work (whole transaction) runs inside it ([TDR-009](TDR-009-retry-and-fault-tolerance.md) §8). |
| Bank simulator | Its own DbContext and migrations, in the schema `bank_simulator` ([TDR-017](TDR-017-bank-simulator-inside-the-wallet-app.md)). It never takes part in the wallet's shared transaction. |

## Consequences

- Strong module boundaries in the data layer, plus true atomicity across modules.
- Slightly more setup (several DbContexts, shared connection) than one big DbContext.

## Alternatives considered

| Option | Why not |
|---|---|
| One DbContext for everything | Simpler, but any module can reach any table, which breaks the modular boundaries. |
| Dapper / raw ADO.NET only | More hand-written SQL and mapping; the owner's default is EF Core. |
| `TransactionScope` across contexts | Works with one connection too, but explicit sharing is clearer and avoids accidental distributed-transaction escalation. |
