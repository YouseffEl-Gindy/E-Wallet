# TDR-001: Backend on .NET (ASP.NET Core)

- **Status:** Accepted
- **Date:** 2026-12-18
- **Related:** [TDR-003](TDR-003-modular-monolith.md), [TDR-008](TDR-008-background-worker-technology.md), [TDR-012](TDR-012-data-access-ef-core.md)

## Context

We need a backend framework for the wallet API, the background workers and the bank simulator.

## Decision

| Detail | Decision | Tag |
|---|---|---|
| Framework | **.NET** with **ASP.NET Core Web API** for the backend. | Agreed |
| Version | **.NET 10 (LTS)**: long-term support, a good fit for a financial system that should not have to upgrade often. | Agreed |
| Build tool | The **.NET 10 SDK**, fixed with a `global.json` file, so every machine and CI build the same way even if a newer SDK is installed. | Agreed |
| Background work | Done with what .NET itself provides (hosted services), with no external scheduling or queue product. See [TDR-008](TDR-008-background-worker-technology.md). | Agreed ("nothing outside .NET, keep it simple") |
| API contracts | Requests and responses use **DTOs**; database entities are never exposed. JSON uses **camelCase**, C# uses **PascalCase**. | Agreed (from the owner's personal coding conventions) |
| Secrets | Never hardcoded. Webhook secret and connection strings come from configuration / environment variables. | Agreed (from conventions) |
| Tests | Every feature needs automated tests before it is considered done. Each PRD acceptance criterion maps to at least one test. | Agreed (from conventions) |
| Time | Code that depends on time (retry waits, webhook delay, reconciliation thresholds) uses .NET's `TimeProvider`, so tests can control time. | Agreed |

## Consequences

- One language and runtime for the wallet, workers and simulator.
- Built-in hosted services remove the need for extra infrastructure ([TDR-008](TDR-008-background-worker-technology.md)).

## Alternatives considered

None: the framework was chosen by the owner.
