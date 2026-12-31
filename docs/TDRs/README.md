# TDRs: Technical Decision Records

Every technical decision of the project: what we chose, **why**, and what we rejected.
Business rules live in [`../PRDs`](../PRDs/README.md); the overall picture is in [`../engineering/architecture.md`](../engineering/architecture.md).

## Status values

| Status | Meaning |
|---|---|
| **Accepted** | Decided by the product owner. |
| **Proposed** | Suggested design, waiting for the owner's approval. |
| **Superseded by TDR-xxx** | Replaced by a newer decision (old records are kept, never deleted). |

A TDR can be *Accepted* overall while some details inside it are *Proposed*; each detail is tagged.

## Index

| ID | Decision | Status |
|---|---|---|
| [TDR-001](TDR-001-dotnet-backend.md) | Backend on .NET (ASP.NET Core) | Accepted |
| [TDR-002](TDR-002-sql-server.md) | SQL Server as the database | Accepted |
| [TDR-003](TDR-003-modular-monolith.md) | Modular monolith architecture | Accepted |
| [TDR-004](TDR-004-money-as-integer-minor-units.md) | Money stored as integer minor units, never floating point | Accepted |
| [TDR-005](TDR-005-double-entry-ledger.md) | Two-sided (double-entry) ledger with holds; wallet = company liability, company bank account = asset | Accepted |
| [TDR-006](TDR-006-idempotency-and-concurrency.md) | Idempotency keys + concurrency control (holds, per-account lock) | Accepted |
| [TDR-007](TDR-007-transactional-outbox.md) | Transactional outbox for all bank requests | Accepted |
| [TDR-008](TDR-008-background-worker-technology.md) | Worker technology: .NET `BackgroundService`, woken only when needed; outbox table as the queue, no broker | Accepted |
| [TDR-009](TDR-009-retry-and-fault-tolerance.md) | Retry and fault tolerance for bank communication | Accepted |
| [TDR-010](TDR-010-bank-simulator-and-webhooks.md) | Bank simulator (answers chosen by us), async results via webhook | Accepted; form, storage and control access superseded by TDR-017 |
| [TDR-011](TDR-011-reconciliation-job.md) | Reconciliation job: our status follows the bank's | Accepted |
| [TDR-012](TDR-012-data-access-ef-core.md) | Data access with EF Core, one DbContext per module | Accepted |
| [TDR-013](TDR-013-authentication-and-authorization.md) | Authentication and authorization: phone number login, roles, branch credentials | Accepted |
| [TDR-014](TDR-014-web-app.md) | One web app for customers, branches and admins | Accepted |
| [TDR-015](TDR-015-testing-tools.md) | Testing tools: xUnit v3, real SQL Server for integration tests | Accepted |
| [TDR-016](TDR-016-repository-ci-and-hosting.md) | Public GitHub repository, GitHub Actions for CI/CD, Azure free hosting as a demo | Accepted |
| [TDR-017](TDR-017-bank-simulator-inside-the-wallet-app.md) | The bank simulator runs inside the wallet app, called by real HTTP, with its own schema | Accepted |
| [TDR-018](TDR-018-api-conventions.md) | API conventions: endpoints per module, ProblemDetails with a code, antiforgery token | Accepted |
| [TDR-019](TDR-019-web-app-hosting-and-tools.md) | Web app on Vercel, one address for the browser, npm | Accepted |

## Template for new TDRs

```markdown
# TDR-0XX: <decision title>

- **Status:** Proposed | Accepted | Superseded by TDR-0YY
- **Date:** YYYY-MM-DD
- **Related:** PRD-…, TDR-…

## Context
What problem or force makes a decision necessary.

## Decision
What we will do. Tag each detail Agreed / Proposed.

## Consequences
What gets easier, what gets harder, risks.

## Alternatives considered
Each option and why it was not chosen.
```
