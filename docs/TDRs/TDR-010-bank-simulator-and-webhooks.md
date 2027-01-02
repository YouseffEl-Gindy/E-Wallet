# TDR-010: Bank Simulator and Asynchronous Results via Webhook

- **Status:** Accepted. The rows Form, Storage and Protecting the control API are superseded by [TDR-017](TDR-017-bank-simulator-inside-the-wallet-app.md)
- **Date:** 2026-12-18 (revised 2027-01-02)
- **Related:** [PRD-005](../PRDs/PRD-005-bank-simulator.md), [TDR-007](TDR-007-transactional-outbox.md), [TDR-009](TDR-009-retry-and-fault-tolerance.md), [TDR-011](TDR-011-reconciliation-job.md)

## Context

No real bank API is available. The bank holds the **company's single account**. We need a stand-in whose answers
(Approved / Pending / Failed, a failing webhook, ...) are **chosen by us** through options, never decided by the
simulator itself or by the request's content. Final results for Pending requests arrive **later by webhook**. **(Agreed)**

## Decision

### Agreed
- The bank is an **external system**, simulated for now.
- **We choose its answers** from a set of options (scenarios); it never answers "on its own".
- For Pending requests it sends the final result later through a **webhook** to the wallet.

### Details (Agreed)

| Detail | Decision |
|---|---|
| Form (**superseded by TDR-017**) | A **separate small ASP.NET Core app** (`BankSimulator`), its own process, in the same solution, so the HTTP calls, timeouts and lost webhooks are real. |
| Storage (**superseded by TDR-017**) | Its **own SQL Server database**: the bank's records (requests, statuses, scheduled webhooks, current scenario) are independent of ours and survive restarts. |
| Wallet side | An `IBankClient` contract inside BankIntegration. Today it calls the simulator; later a real bank. The wallet never knows it's a simulator. |
| Scenario control | A **control API** on the simulator, used from a page in the admin area ([TDR-017](TDR-017-bank-simulator-inside-the-wallet-app.md)), to set the **current scenario**: Approve, Fail, Pending→Approved, Pending→Failed, Webhook fails, Bank unavailable ([PRD-005 §3](../PRDs/PRD-005-bank-simulator.md)). It applies until changed. The default is Pending→Approved. (Both Agreed.) |
| Status change control | A control call to change a stored request's status (for testing reconciliation corrections). |
| Delayed webhook | When it answers Pending, the simulator saves a "webhook due at" time; its own `BackgroundService` sends due webhooks ([TDR-008](TDR-008-background-worker-technology.md)). The delay is one of the options we choose through the control API; the default is 5 seconds, and it can be 0 to 300 (Agreed). |
| "Webhook fails" scenario | The bank's record becomes Approved after the delay, but no webhook is sent. Reconciliation must find it. |
| Webhook delivery attempts | Each webhook is tried **once**. Lost webhooks are recovered by reconciliation. The try is saved **before** sending, so a webhook that is interrupted when the app stops is lost, and never sent twice. |
| Webhook format | JSON in a `POST`. The header `X-Signature` has the HMAC-SHA256 of the raw body, as 64 small hexadecimal characters. An answer other than 2xx, also a redirect, or none within 10 seconds counts as not delivered. |
| Webhook settings | `Bank:WebhookUrl` (the full address) and `Bank:WebhookSecret`. Without them the app doesn't start. |
| Protecting the control API (**superseded by TDR-017**) | Available only in development / test environments, never in a real deployment. |

### Contract between wallet and simulator (Agreed, endpoint shapes only)

| Call | Direction | Purpose | Main fields |
|---|---|---|---|
| Create request | Wallet → Bank | Deposit to / withdraw from the company account | `reference` (our transaction ID, used for duplicate detection), `type` (Deposit / Withdrawal), `amountMinor` → `status` (Approved / Pending / Failed), `bankReference` |
| Get status | Wallet → Bank | Used by reconciliation, and by the worker after its last attempt | `reference` → `status`, or "not found" |
| Webhook | Bank → Wallet | Final result of a Pending request | `reference`, `bankReference`, `status` (Approved / Failed), `occurredAt` |
| Set scenario | Tester → Bank | Choose how the bank answers, and the webhook delay | `scenario`, `webhookDelaySeconds` (optional) |
| Change stored status | Tester → Bank | Make the bank's record differ from ours | `reference`, `status` |

### Webhook handling on the wallet side (Agreed)

1. **Verify authenticity**: the simulator signs the body with **HMAC-SHA256** using a shared secret (from
   configuration, never hardcoded) and sends the signature in a header. Unsigned or wrongly signed calls are rejected,
   otherwise anyone could mark a top-up as Approved.
2. **Store the received webhook** (raw body + time) for audit.
3. **Apply the result** through the Transactions contract's `ApplyBankResult`, the same path used by the worker. It
   only changes a transaction that is still **Pending**.
4. Answer **2xx only after** saving. A webhook for an already-finished transaction changes nothing and returns 2xx.
   If it contradicts our status, the next reconciliation run will make us match the bank ([TDR-011](TDR-011-reconciliation-job.md)).
5. A correctly signed webhook with a **reference we don't know** is stored, an error is logged, nothing changes, and we
   answer 200. Each webhook is sent once, so an error answer would help nobody.

### Duplicate detection at the bank (Agreed)
A **unique index on `reference`** in the simulator. A repeated create request returns the existing record, and is
never processed twice. This makes the worker's at-least-once delivery safe.

## Consequences

- Every failure path (decline, pending, lost webhook, outage, changed record) can be produced on demand and tested.
- Swapping in a real bank later means a new `IBankClient` implementation and webhook mapping; the control API disappears.
- One more project in the solution; it runs inside the wallet app ([TDR-017](TDR-017-bank-simulator-inside-the-wallet-app.md)).

## Alternatives considered

| Option | Why not |
|---|---|
| Outcome chosen by "magic" amounts (first draft) | Rejected in review: the owner wants to choose the answers himself, independent of the input. |
| Random outcomes | Not predictable; tests couldn't rely on them. |
| Simulator as an in-process module | No real network, so timeouts and lost webhooks can't really happen. Still useful as a fast fake in unit tests. |
