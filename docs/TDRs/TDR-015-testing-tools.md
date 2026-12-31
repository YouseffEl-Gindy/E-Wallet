# TDR-015: Testing Tools and the Test Database

- **Status:** Accepted
- **Date:** 2026-12-27
- **Related:** [TDR-001](TDR-001-dotnet-backend.md), [TDR-002](TDR-002-sql-server.md), [TDR-003](TDR-003-modular-monolith.md)

## Context

Every feature needs automated tests (TDR-001), but no record said which tools to use, or which database the tests run on. Our money rules depend on real SQL Server behavior: row locks, `CHECK` constraints and unique indexes.

## Decision

| Detail | Decision | Tag |
|---|---|---|
| Test framework | **xUnit v3**, run with `dotnet test`. | Agreed |
| Integration test database | **Real SQL Server everywhere.** On the developer's machine: the local SQL Server Express, with separate test databases that the tests create and delete. In CI: a temporary SQL Server container. | Agreed |
| Development data | Tests never use the development database or a deployed one. | Derived (tests create and delete their own) |
| Tests through HTTP | Microsoft's `Microsoft.AspNetCore.Mvc.Testing` package, which starts the real app inside the test. | Derived (part of ASP.NET Core) |
| Module boundaries | A test checks the project references, so a module that references another module's implementation fails CI. It is our own small test, with no extra library. | Derived (TDR-003 rule 2) |
| Web app | **Vitest** and **React Testing Library**: component tests with a fake API, run in CI on every pull request. | Agreed |
| The full path in a real browser | Tried by hand on the demo. | Agreed |

## Consequences

- A passing test proves what the real database does, not an imitation of it.
- Integration tests are slower than unit tests, and need SQL Server running on the machine.

## Alternatives considered

| Option | Why not |
|---|---|
| MSTest | Microsoft's own framework, but the owner chose xUnit. |
| SQLite for local tests | It doesn't lock rows like SQL Server, so money tests could pass locally and be wrong. |
| EF Core in-memory database | No constraints, locks or real transactions. |
| Playwright for the web app | Stronger proof, but slower CI and more to maintain. |
