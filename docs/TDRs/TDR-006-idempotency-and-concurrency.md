# TDR-006: Idempotency Keys and Concurrency Control (Holds + Wallet Lock)

- **Status:** Accepted
- **Date:** 2026-12-18 (revised 2026-12-18 after the owner's review)
- **Related:** [PRD-001](../PRDs/PRD-001-e-wallet-overview.md) (BR-04, BR-05), [TDR-002](TDR-002-sql-server.md), [TDR-005](TDR-005-double-entry-ledger.md)

## Context

1. **Duplicates**: a double tap, a branch app retry or a network replay can send the same operation twice.
2. **Concurrent operations**: a customer may start several operations at once. The owner's rule (Agreed, revised in
   review): Pending amounts are **held**, and the customer can do other operations with the remaining available
   balance. Two simultaneous debits must never spend the same money.

> **Changed in review:** the earlier rule "a customer can't start a new operation while one is Pending" is
> **replaced** by the holds rule. The filtered unique index on Pending transactions is removed.

## Decision

### Agreed
- Every operation request carries an **idempotency key**. A request with a key already used is **rejected**.
- Pending debits are **held**; other operations may run against the available balance.

### Mechanism (Agreed)

| Detail | Decision |
|---|---|
| Where the key comes from | The caller (branch app or customer app) generates it and sends it in an `Idempotency-Key` HTTP header. **Required** on top-up, withdraw and P2P. It must be a **GUID**; anything else is rejected with 400. |
| Key scope | Unique **per wallet**. |
| Storage | On the transaction row, with a **unique index** on (wallet, idempotency key), so the database refuses a duplicate even when two identical requests arrive at the same millisecond. |
| Duplicate response | Rejected (**Agreed**) with HTTP `409 Conflict`, including the original transaction's ID and status, so the caller can see what happened to the first request. |
| Keys of rejected requests | Validation rejections are not saved (Agreed), so their keys stay unused. |
| Trying again after Failed | A Failed transaction keeps its key. Trying again is a new operation with a **new** key. |
| Serializing balance checks | Every debit (withdraw, P2P) takes an **update lock on the wallet's ledger account row** inside its database transaction, then checks `available = Balance − HeldAmount ≥ amount`, then writes the hold or the posting. Two debits on the same wallet run one after the other, never interleaved. |
| Credits (top-up approved, P2P received) | Don't need an available-balance check; they update the account row normally (which also row-locks it briefly). |
| Database safety net | `CHECK (Balance − HeldAmount ≥ 0)` on customer wallet accounts ([TDR-005](TDR-005-double-entry-ledger.md)). Even with a code bug, the database refuses an overspend. |
| Deadlock avoidance | A P2P transfer locks **both** account rows, always in the same order (lowest account ID first). Otherwise A→B and B→A at the same moment could each hold one lock and wait forever. |

## Consequences

- Duplicate operations are impossible, enforced by the database.
- Customers are never blocked by a long-Pending operation; they just can't use the held part.
- Reconciliation is still needed to resolve long-Pending transactions, otherwise their amounts stay held.

## Alternatives considered

| Option | Why not |
|---|---|
| One operation at a time per customer (first draft) | Replaced by the owner in review. |
| Return the original result for a repeated key (common in payment APIs) | The owner chose **reject** (confirmed twice). |
| Application-only "SELECT then INSERT" checks | Two simultaneous requests can both pass. |
| Optimistic concurrency (row version + retry loop) | Also works, but needs retry loops; a short row lock is simpler here. |
