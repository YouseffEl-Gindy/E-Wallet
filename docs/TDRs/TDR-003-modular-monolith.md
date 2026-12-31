# TDR-003: Modular Monolith Architecture

- **Status:** Accepted
- **Date:** 2026-12-18
- **Related:** [architecture.md](../engineering/architecture.md), [TDR-002](TDR-002-sql-server.md), [TDR-012](TDR-012-data-access-ef-core.md)

## Context

We want clear separation between business areas (transactions, ledger, bank integration, reconciliation) without the
operational cost of microservices (network calls between services, distributed transactions, many deployments).

## Decision

**Modular monolith (Agreed):** one deployable wallet application, split internally into modules with strict boundaries.

### Modules (Agreed)

| Module | Owns | Responsibility |
|---|---|---|
| **Identity** | Users, roles, branches | Sign-up, login, roles (customer, branch, admin), branch credentials, national ID number ([TDR-013](TDR-013-authentication-and-authorization.md)). |
| **Wallets** | Customer wallets | One wallet per **phone number**; finds a wallet by phone number; links each wallet to its ledger account. |
| **Transactions** | Transactions, idempotency keys | The three use cases (top-up and withdraw requested by a branch, P2P by a customer); the transaction status machine; applying the bank's final result; reconciliation corrections to match the bank. |
| **Ledger** | Accounts, holds, journal entries | Double-entry postings; holds; balance / held / available; the system of record. The per-account row lock that serializes debits lives here. Knows nothing about banks or requests. |
| **BankIntegration** | Outbox, received webhooks | Outbox queue and the dispatcher worker; HTTP client to the bank; webhook endpoint; bank status lookup. |
| **Reconciliation** | Reconciliation runs, discrepancies | The scheduled job comparing our transactions with the bank's records. |

### Boundary rules (Agreed)

1. Each module has a **public contract** (interfaces + DTOs) and a **private implementation**. Other modules may use
   only the contract.
2. The rule is enforced by **project references**: a module project references other modules' *Contracts* projects
   only, never their implementation. Implementation types are `internal`.
3. Each module owns its **own database schema** and only touches its own tables ([TDR-002](TDR-002-sql-server.md)).
4. Modules call each other **in-process** (a normal method call through the contract), never over HTTP.
5. When one business operation must write to several modules atomically (e.g. withdraw = transaction + ledger reserve
   + outbox), all modules take part in **one shared database transaction** ([TDR-012](TDR-012-data-access-ef-core.md)).
6. **One host** (the ASP.NET Core app) wires up all modules, exposes the HTTP API and runs the background workers. Each
   module owns its endpoints ([TDR-018](TDR-018-api-conventions.md)).
7. No module may reference the **BankSimulator** project, and it references no module
   ([TDR-017](TDR-017-bank-simulator-inside-the-wallet-app.md)).

### Solution layout (Agreed, folders only, created when coding starts)

```
src/
  Host/                         ASP.NET Core app: startup, HTTP pipeline, wiring of modules
  Modules/
    Identity/         Identity.Contracts/         Identity/
    Wallets/          Wallets.Contracts/          Wallets/
    Transactions/     Transactions.Contracts/     Transactions/
    Ledger/           Ledger.Contracts/           Ledger/
    BankIntegration/  BankIntegration.Contracts/  BankIntegration/
    Reconciliation/   Reconciliation.Contracts/   Reconciliation/
  Shared/                       Small shared building blocks only (e.g. unit of work, Money type)
  BankSimulator/                The simulated bank. Runs inside the Host, called by HTTP only (see TDR-017)
  WebApp/                       The web app: customer, branch and admin areas (see TDR-014, TDR-019)
tests/
  <one test project per module> + integration tests for the host
```

## Consequences

- One deployment, one database transaction for cross-module operations, simple debugging.
- Modules can later be extracted into services if needed, because they only talk through contracts.
- Discipline is needed to keep the `Shared` project small; business logic never goes there.

## Alternatives considered

| Option | Why not |
|---|---|
| Classic layered monolith (Controllers / Services / Repositories) | No business boundaries; everything can call everything. |
| Microservices | Distributed transactions and network failures between our own services; far more complexity than needed now. |
