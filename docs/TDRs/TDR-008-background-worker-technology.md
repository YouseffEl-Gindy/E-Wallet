# TDR-008: Worker Technology: `BackgroundService` + `PeriodicTimer`, Outbox Table as the Queue

- **Status:** Accepted
- **Date:** 2026-12-18
- **Related:** [TDR-007](TDR-007-transactional-outbox.md), [TDR-009](TDR-009-retry-and-fault-tolerance.md), [TDR-011](TDR-011-reconciliation-job.md)

## Context

The owner asked for:
- a **queue + worker** that sends bank requests one by one;
- technology **from .NET itself**, nothing outside .NET, **simple for now**;
- no message broker for now (maybe in the future).

## Decision (Agreed)

| Detail | Decision |
|---|---|
| Worker type | **ASP.NET Core hosted service**: a class derived from `BackgroundService` (built into .NET, `Microsoft.Extensions.Hosting`). |
| Timing: `OutboxDispatcher` and the simulator's webhook sender | They **wake up only when needed** (changed on 2026-12-31): right after new work is committed, or when the next waiting item is due. When nothing is waiting, they don't touch the database. The wake-up signal is only in memory, so every start of the app begins by checking the table. |
| Timing: `ReconciliationJob` | `PeriodicTimer` (built into .NET), with an interval from configuration. |
| The queue | The **outbox table itself** is the queue ([TDR-007](TDR-007-transactional-outbox.md)). Every time it wakes up, the worker takes the oldest message that is due (status Pending and next attempt time ≤ now), handles it, and repeats until none are due. |
| One by one | The dispatcher processes **one message at a time** (Agreed: "one by one"). |
| Ordering | Oldest due message first. A message waiting for a retry does **not** block the others (no head-of-line blocking). Strict order between messages is not needed: each bank request is independent, and the money for a withdrawal is already held when the message is created ([TDR-006](TDR-006-idempotency-and-concurrency.md)). |
| Database access in the worker | Hosted services are singletons, so the worker creates a **new DI scope each time it wakes up** to get scoped services (DbContexts). This is the pattern documented by Microsoft for hosted services. |
| Where it runs | Inside the **same process** as the wallet API (the modular monolith host). |
| Workers in this design | `OutboxDispatcher` (BankIntegration module), `ReconciliationJob` (Reconciliation module, [TDR-011](TDR-011-reconciliation-job.md)). The bank simulator uses the same technique for its delayed webhooks ([TDR-010](TDR-010-bank-simulator-and-webhooks.md)). |
| Shutdown | The worker respects the host's stopping token. A message interrupted mid-way stays Pending and is retried (safe, because delivery is at-least-once with duplicate detection at the bank). |

## Consequences

- No new infrastructure or packages: only .NET.
- Durable: the queue is in SQL Server, so nothing is lost on crash.
- Almost no delay between the request and sending it to the bank, and an idle app lets the free database rest
  ([TDR-016](TDR-016-repository-ci-and-hosting.md)). The `ReconciliationJob` still uses the database every 5 minutes while the app is awake.
- A little more code than checking every few seconds: the signal, and working out when the next item is due.
- **Single instance assumed.** If the API is ever run on several servers, each would run a dispatcher. Then the claim
  step must lock rows (SQL Server `UPDLOCK, READPAST` hints) so two instances never take the same message, or the
  workers move to a separate single process. Not needed now.

## Alternatives considered

| Option | Why not (for now) |
|---|---|
| `System.Threading.Channels` (in-memory queue) as the queue | Messages are lost on crash. An in-memory signal is only used to say "wake up now"; the table stays the queue. |
| Checking the outbox every few seconds (the first decision) | Simpler, but it keeps the free Azure database awake whenever the app is awake. |
| Hangfire / Quartz.NET | External libraries with their own storage and dashboards; more than we need, and the owner wants .NET only. |
| Message broker (RabbitMQ, Azure Service Bus, Kafka) | External infrastructure. Possible future step: the outbox dispatcher would publish to the broker instead of calling the bank directly. |
| Separate Worker Service process | Cleaner isolation, but one more thing to deploy. Can be split out later with no design change, since the worker uses only module contracts. |
| `System.Threading.Timer` | `PeriodicTimer` is the async-friendly option and never runs two ticks on top of each other. |
