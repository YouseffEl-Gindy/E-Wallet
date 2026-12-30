# Review checklist

The PRDs and TDRs are the source of truth. If this list and a TDR disagree, follow the TDR and tell the owner.

## Correctness

- Every acceptance criterion of the task is really met, not only tested.
- Nothing extra was built that the task doesn't ask for.
- Money is `long` / `BIGINT` minor units everywhere: no `float`, `double` or `decimal` (TDR-004).
- Every journal entry balances, and entries are never updated or deleted (TDR-005).
- Debits check the **available** balance under the account row lock; P2P locks the lowest account ID first (TDR-006).
- What must be saved together is in one database transaction (architecture §9).
- The bank is called only by the outbox worker, never inside a customer or branch request (TDR-007).
- Results from the bank are applied only while the transaction is Pending; only reconciliation changes a finished one (TDR-009, TDR-011).

## Architecture and module boundaries (TDR-003)

- A module references other modules' **Contracts** projects only.
- Implementation types are `internal`; only contracts are `public`.
- A module reads and writes only its own schema and DbContext, with no foreign keys to other modules (TDR-002, TDR-012).
- Business logic is in its module, not in controllers, the Host, `Shared` or the web app.

## Abstraction leakage

- Contracts and API responses don't expose EF entities, `IQueryable`, `DbContext`, or HTTP and SQL types.
- Only BankIntegration knows about the bank's HTTP format; the other modules don't know it is a simulator.
- Database and library exceptions are turned into the module's own results before they leave it.
- No interface or layer exists without a real reason (a module contract, or something tests must replace).

## Packages isolated

- A NuGet package is referenced only by the project that uses it, not by `Shared` or a Contracts project for convenience.
- Types from a package don't appear in another module's contracts.
- A new package (NuGet or npm) has the owner's approval and a TDR. Backend work stays with what .NET provides (TDR-008).
- `dotnet list package --vulnerable --include-transitive` and `npm audit` show nothing new.

## .NET

- **Names:** `PascalCase` for types, methods and properties; `camelCase` for parameters and locals; `_camelCase` for private fields; `I` prefix for interfaces; `Async` suffix for async methods. A method name is a verb that says what it does.
- Nullable reference types are on, with no `!` used to hide a real possible null.
- Async all the way: no `.Result`, `.Wait()` or `async void`; `CancellationToken` is passed through.
- Dependency injection lifetimes are right: a singleton (every `BackgroundService` is one) creates a scope to use a DbContext.
- `HttpClient` comes from `IHttpClientFactory`, with a timeout.
- `TimeProvider` is used instead of `DateTime.Now` / `UtcNow`; stored times are UTC.
- EF Core: read-only queries use `AsNoTracking` or a projection, no query runs inside a loop, and raw SQL uses parameters.
- Requests and responses are DTOs with validation; JSON is camelCase; errors have one shape and the right status code.
- Errors aren't swallowed: no empty `catch`, and the log says what happened.
- Settings and secrets come from configuration.

## Next.js

- TypeScript strict, with no `any` and no `@ts-ignore`.
- Server Components by default; `"use client"` only where there is interaction or browser state.
- **Names:** `PascalCase` for components, `camelCase` for functions and variables, `use` prefix for hooks.
- Small components with one job. API calls go through one API client, not spread over components.
- No business rules in the web app; money is only formatted there (TDR-014).
- Loading, empty, error and Pending states are shown. Status refresh stops when the operation is finished or the page closes.
- Works with a keyboard; inputs have labels.
- No secret in code that reaches the browser (including `NEXT_PUBLIC_` variables).

## Security (TDR-013)

- Every endpoint says who may call it. A customer's wallet comes from the login, never from an ID in the request.
- Requests that change something have CSRF protection.
- The webhook checks its signature before doing anything.
- National ID numbers, passwords and secrets never appear in logs, errors or responses to the wrong role.

## Tests

- Each criterion has a test that fails if the behavior breaks. Look for tests that can't fail, or that only check a mock.
- Rejections, limits and failures are covered, not only the success case.
- Tests don't depend on their order, the real clock or `Sleep`.
- No test was deleted, skipped or weakened.
