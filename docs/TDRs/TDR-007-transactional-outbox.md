# TDR-007: Transactional Outbox for All Bank Requests

- **Status:** Accepted
- **Date:** 2026-12-18
- **Related:** [TDR-008](TDR-008-background-worker-technology.md), [TDR-009](TDR-009-retry-and-fault-tolerance.md), [PRD-002](../PRDs/PRD-002-top-up.md), [PRD-003](../PRDs/PRD-003-withdraw.md)

## Context

When a customer requests a top-up or withdrawal, we must (1) save the transaction and (2) tell the bank. If we call the
bank directly inside the request:

- the database can commit but the bank call fails → the bank never hears about it, or
- the bank call succeeds but the database commit fails → the bank moved money we have no record of.

A database and an HTTP call cannot be made atomic together.

## Decision

### Agreed
- Use the **outbox pattern**. Bank requests "live" in an **outbox**; a **worker** takes them from the outbox and
  sends them to the bank **one by one**, so no request is lost halfway and the application is resilient.
- The outbox acts as the **queue** between the application and the bank.

### Details (Agreed)

| Detail | Decision |
|---|---|
| Atomic write | The outbox message is inserted **in the same database transaction** as the Pending transaction (and, for withdraw, the hold). Either all exist, or none. |
| Location | An `Outbox` table in the wallet database, owned by the **BankIntegration** module. Other modules add messages only through BankIntegration's contract (enlisting in the shared transaction). |
| Message content | Message ID, type (Deposit / Withdrawal on the company's bank account), payload (transaction reference = our transaction ID, amount in minor units), created time. Customers have no bank accounts, so no account reference is sent. |
| Processing state | Status (Pending → Sent, or Pending → Abandoned after the last failed attempt), attempt count, next attempt time, last error, sent time. Survives restarts because it is in the database. |
| Reference sent to the bank | Our **transaction ID**. The bank uses it to detect duplicates ([TDR-010](TDR-010-bank-simulator-and-webhooks.md)). |
| Delivery guarantee | **At least once.** A crash after the bank received a request but before we marked it Sent leads to a resend; the bank's duplicate detection makes it harmless. |
| "Sent" means | The bank **acknowledged** the request (answered Approved, Pending or Failed). Technical errors leave the message Pending for retry, up to the attempt limit ([TDR-009](TDR-009-retry-and-fault-tolerance.md)). |
| Applying an immediate final answer | If the bank answers Approved/Failed right away, the worker marks the message Sent **and** applies the result (transaction status + ledger) in **one** database transaction. |
| Cleanup | Sent messages are kept (audit). Archiving or deleting old ones is left for later. |

## Consequences

- No lost requests: if the app crashes, the message is still in the table and will be sent after restart.
- Customer requests stay fast: the API only writes to the database; the slow bank call happens in the background.
- The customer sees **Pending** first, then the final status.

## Alternatives considered

| Option | Why not |
|---|---|
| Call the bank directly in the HTTP request | Not atomic (see Context); a slow bank also makes the API slow. |
| In-memory queue only (e.g. `Channel<T>`) | Lost on crash or restart. |
| Message broker (RabbitMQ, Azure Service Bus) | Extra infrastructure; the owner wants .NET only for now. A broker can be added later **behind** the outbox (the outbox would publish to the broker). |
