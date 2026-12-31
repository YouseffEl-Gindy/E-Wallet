# PRD-002: Top-up (Cash In at a Branch)

- **Status:** Approved by the owner (2026-12-27)
- **Date:** 2026-12-18 (revised 2026-12-18)
- **Related:** [PRD-001](PRD-001-e-wallet-overview.md), [PRD-005](PRD-005-bank-simulator.md), [TDR-005](../TDRs/TDR-005-double-entry-ledger.md), [TDR-007](../TDRs/TDR-007-transactional-outbox.md)

## 1. User story

As a customer, I go to a company branch with cash and ask them to put it in my wallet (on my phone number).
**The branch** uses the e-wallet API to deposit the money into my wallet. **(Agreed)**

## 2. Input (sent by the branch)

| Field | Description | Tag |
|---|---|---|
| Customer phone number | Identifies the wallet. | Agreed (wallet is on the phone number) |
| Amount | Whole number of minor units, from 1 EGP to 50,000 EGP (BR-11). | Agreed |
| Idempotency key | Unique per request. | Agreed |
| Branch identity | Known from the branch's own API credential. The branch ID is saved on the transaction. | Agreed |

## 3. Flow (business view)

1. The customer gives cash to the branch. The branch calls the e-wallet API with the phone number and the amount. **(Agreed)**
2. The system checks: the key was not used before (BR-04), the wallet exists, and the amount is valid. **(Agreed / Derived)**
3. If a check fails → the request is rejected, and nothing is saved. **(Agreed)**
4. Otherwise, a **Transaction is created as Pending**, and a request to the bank ("deposit into the company's
   account") is **queued** in the outbox. Both are saved together. **(Agreed: outbox)**
5. The branch immediately gets "accepted, Pending" with the transaction ID. **(Agreed)**
6. While Pending, the money is **not** in the wallet yet and can't be used. **(Agreed: BR-06)**
7. The worker sends the request to the bank. The bank answers **Approved**, **Pending** or **Failed**; a Pending
   answer is followed later by a **webhook** with the final result. **(Agreed)**
   - **Approved** → the wallet is credited, and the transaction becomes **Completed**.
   - **Failed** → nothing is credited, and the transaction becomes **Failed**.
   - **Bank can't be reached** after all the worker's attempts → the transaction becomes **Failed**. **(Agreed)**
   - **The bank refuses our request as invalid** (a bug on our side) → the transaction becomes **Failed** at once, with
     the reason "technical error". **(Agreed)**
8. If the webhook is lost, or the bank's record later differs from ours, **reconciliation** sets our status to the
   bank's ([PRD-006](PRD-006-reconciliation.md)). **(Agreed)**

If the top-up ends **Failed**, the branch **gives the cash back** to the customer. **(Agreed)** If reconciliation later
changes a finished top-up, an admin settles the cash with the customer ([PRD-006 §4](PRD-006-reconciliation.md)). **(Agreed)**

## 4. Business rules

| ID | Rule | Tag |
|---|---|---|
| TU-01 | Money is credited **only when the bank approves**. | Agreed (BR-06) |
| TU-02 | A bank **Failed** answer is final for the worker (not retried); only technical failures are retried, a limited number of times. Reconciliation can still correct it to match the bank. | Agreed |
| TU-03 | The same top-up is never credited twice, even if the bank's answer arrives more than once. | Derived |

## 5. Ledger effect (Agreed: the company owes the customer, and its bank account grows; total = 0)

| When | Account | Debit | Credit |
|---|---|---|---|
| Bank Approved | Company bank account (asset) | amount | |
| | Customer wallet (liability) | | amount |

## 6. Acceptance criteria

| ID | Criterion |
|---|---|
| AC-TU-01 | A valid top-up request from a branch creates one Pending transaction and one outbox message, and returns the transaction ID with status Pending. |
| AC-TU-02 | While the top-up is Pending, the wallet balance and available balance don't change. |
| AC-TU-03 | On bank Approved (directly or by webhook), the transaction becomes Completed and the balance increases by exactly the amount; the company bank account increases by the same amount. |
| AC-TU-04 | On bank Failed, the transaction becomes Failed and no balance changes. |
| AC-TU-05 | A repeated Approved webhook increases the balance only once. |
| AC-TU-06 | If the bank is unreachable, the transaction stays Pending while the worker retries. If the bank recovers before the last attempt, the request goes through normally. |
| AC-TU-07 | If the webhook is lost, reconciliation later sets the bank's status and the matching ledger entries. |
| AC-TU-08 | A top-up for a phone number with no wallet is rejected. |
| AC-TU-09 | If the bank is still unreachable after the last attempt, the transaction becomes Failed, no balance changes, and the result says to try again. |
| AC-TU-10 | The saved transaction shows which branch made it. |
