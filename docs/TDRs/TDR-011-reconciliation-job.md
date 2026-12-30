# TDR-011: Reconciliation Job

- **Status:** Accepted
- **Date:** 2026-12-18 (revised 2026-12-18 after the owner's review)
- **Related:** [PRD-006](../PRDs/PRD-006-reconciliation.md), [TDR-005](TDR-005-double-entry-ledger.md), [TDR-008](TDR-008-background-worker-technology.md), [TDR-010](TDR-010-bank-simulator-and-webhooks.md)

## Context

A webhook can fail, or a failure can happen in the middle, so our record can differ from the bank's. The owner wants a
periodic job that compares our transactions with the bank's records. **Where they differ, our status is changed to
the bank's, even for Completed / Failed transactions.** The exception is a change that would take money the customer
has already spent: that goes to a person. **(Agreed)**

## Decision

### Technology (Agreed)

| Detail | Decision |
|---|---|
| Scheduler | `BackgroundService` + `PeriodicTimer` inside the wallet host, the same built-in .NET technique as the outbox worker ([TDR-008](TDR-008-background-worker-technology.md)). |
| Interval / thresholds | Configuration values. Runs every **5 minutes** (Agreed). Pending counts as "stuck" after **2 minutes**, and finished transactions are compared for the last **7 days** (Agreed; reasons in [PRD-006 §6](../PRDs/PRD-006-reconciliation.md)). |
| Overlapping runs | `PeriodicTimer` never starts a tick while the previous one is running. |
| Module | **Reconciliation**. Uses BankIntegration (status lookup) and Transactions (read; `ApplyBankResult`; `CorrectToBankStatus`). Owns runs, corrections and discrepancies. |

### What a run does

| Step | Situation | Action | Tag |
|---|---|---|---|
| 1 | Pending (already sent to the bank) for longer than the threshold | Ask the bank. Final status → `ApplyBankResult` (same path as the webhook, only if still Pending). Still Pending → skip. Not found → discrepancy. | Agreed (catch lost webhooks) |
| 2 | Pending, outbox not yet sent | Skip: the worker is still retrying. | Agreed |
| 3 | Completed / Failed within the look-back window | Ask the bank. **Different final status → `CorrectToBankStatus`**: change our status to the bank's and post the correcting entries ([PRD-006 §4](../PRDs/PRD-006-reconciliation.md)). Bank says Pending / not found → discrepancy, except "not found" for a transaction that Failed because the bank was unreachable: that is a match. Transactions that already have a discrepancy (open or handled) are skipped. | Agreed (change to bank's status) |
| 4 | End of run | Save the run record (counts, errors). | Agreed |

### `CorrectToBankStatus` (Agreed)

- Runs in **one database transaction**: status change + correcting journal entry + a **correction record** (old
  status, new status, run ID, time).
- Only changes the transaction if its status is still the one we read (a conditional update), so a concurrent change
  can't cause a double correction.
- Never edits old ledger entries; it always adds new ones (append-only ledger, [TDR-005](TDR-005-double-entry-ledger.md)).
- **If the correction would take more than the customer's available balance, it is not applied (Agreed).** The check is
  done under the same account row lock as any debit. Status and money stay unchanged, and an open discrepancy is
  recorded for a person. The `CHECK (Balance − HeldAmount ≥ 0)` constraint stays as the safety net.
- A transaction has at most **one discrepancy** (enforced by a unique index on the transaction ID), so running every 5
  minutes doesn't fill the table with copies, and a handled one isn't reported again.
- The **correction record** also holds the state of the cash: "not settled" until an admin marks it as handled, with who
  did it and when. The admin's list is simply the correction records that are not settled. (The list is Agreed.)

A failure on one transaction is logged and the run moves on; a failed run doesn't stop future runs.

## Consequences

- Lost webhooks and later changes at the bank are both brought in line automatically.
- A customer's balance can go down after the fact (e.g. a top-up the bank later says failed). That is the owner's
  rule (the bank is the source of truth). It never goes below zero: that case goes to a person.
- With a real bank, one status call per transaction may be too many; a bulk settlement report would be preferred if offered.

## Alternatives considered

| Option | Why not |
|---|---|
| Flag differences for a person, never change finished transactions (first draft) | Rejected in review: the owner wants our status to follow the bank. |
| Hangfire / Quartz.NET | External libraries; a fixed interval is enough. |
| SQL Server Agent / OS scheduler | Logic outside the app; can't use module contracts. |
