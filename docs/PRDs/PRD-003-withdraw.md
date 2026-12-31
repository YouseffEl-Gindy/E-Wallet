# PRD-003: Withdraw (Cash Out at a Branch)

- **Status:** Approved by the owner (2026-12-27)
- **Date:** 2026-12-18 (revised 2026-12-18)
- **Related:** [PRD-001](PRD-001-e-wallet-overview.md), [PRD-005](PRD-005-bank-simulator.md), [TDR-005](../TDRs/TDR-005-double-entry-ledger.md), [TDR-007](../TDRs/TDR-007-transactional-outbox.md)

## 1. User story

As a customer, I go to a company branch and ask to withdraw money from my wallet as cash. **The branch** uses the
e-wallet API to withdraw from my wallet. After that, the company no longer owes me that amount, and the company takes
the money out of its bank account (in its own way). **(Agreed)**

## 2. Input (sent by the branch)

| Field | Description | Tag |
|---|---|---|
| Customer phone number | Identifies the wallet. | Agreed |
| Amount | Whole number of minor units, from 1 EGP to 50,000 EGP (BR-11), and ≤ available balance. | Agreed / Derived (≤ available) |
| Idempotency key | Unique per request. | Agreed |
| Branch identity | Known from the branch's own API credential. The branch ID is saved on the transaction. | Agreed |
| Identity confirmed | The branch employee confirms that this person is the wallet owner (see below). | Agreed |

### Checking the customer's identity (Agreed)

This check is done by a **person, not by the system**:

1. The customer shows their national ID card at the branch.
2. The employee compares the number on the card with the national ID number saved in the system for that wallet.
3. The employee marks **confirmed** or **not confirmed**.
4. If it is not confirmed (the number is different, or the customer refuses to show the card), the withdrawal does not
   go ahead.

The system only checks that the confirmation is there, and saves it on the transaction. **(Agreed)** The
national ID number is there because it is required at sign-up ([PRD-007](PRD-007-accounts-and-web-app.md)). **(Agreed)**

## 3. Flow (business view)

1. The branch calls the e-wallet API with the phone number and the amount. **(Agreed)**
2. The system checks: the identity is confirmed, the key was not used before (BR-04), and the amount is valid and ≤ the **available** balance
   (BR-12). **(Agreed / Derived)**
3. If a check fails → the request is rejected, and nothing is saved. **(Agreed)**
4. Otherwise, all of these are saved together:
   - a **Transaction as Pending**, **Agreed**
   - a **hold** of the amount on the wallet: it can't be spent while Pending, **Agreed (BR-05)**
   - a request to the bank ("withdraw from the company's account") in the **outbox**. **Agreed**
5. The branch immediately gets "accepted, Pending" with the transaction ID. **(Agreed)**
6. While Pending, the customer can still do other operations with the rest of the available balance. **(Agreed: BR-05)**
7. The worker sends the request to the bank; the answer is Approved / Pending / Failed, and Pending is followed by a
   webhook. **(Agreed)**
   - **Approved** → the hold becomes a real debit: the wallet balance and the company bank account both go down.
     The transaction becomes **Completed**.
   - **Failed** → the hold is released; the money is available again. The transaction becomes **Failed**.
   - **Bank can't be reached** after all the worker's attempts → same as Failed, and the hold is released. **(Agreed)**
   - **The bank refuses our request as invalid** (a bug on our side) → same as Failed, with the reason "technical
     error", and the hold is released. **(Agreed)**
8. Lost webhook or a different status at the bank → reconciliation sets our status to the bank's. **(Agreed)**

The branch hands over the cash **only after the transaction is Completed**. **(Agreed)** If reconciliation later changes
a finished withdrawal, an admin settles the cash with the customer ([PRD-006 §4](PRD-006-reconciliation.md)). **(Agreed)**

## 4. Business rules

| ID | Rule | Tag |
|---|---|---|
| WD-01 | The amount is **held** while Pending: still in the balance, but not available. | Agreed (BR-05) |
| WD-02 | On Failed, the hold is released. No ledger entries are needed, because no money moved. | Agreed |
| WD-03 | A bank **Failed** answer is final for the worker; only technical failures are retried, a limited number of times. Reconciliation can still correct it. | Agreed |
| WD-04 | A withdrawal is never paid out twice, even if it is sent to the bank more than once or the result arrives more than once. | Derived |

## 5. Ledger effect (Agreed: the liability and the bank asset both go down)

| When | Effect |
|---|---|
| Request accepted | **Hold** placed on the customer wallet (not a ledger entry: no money moves yet). |
| Bank Approved | Ledger: **Debit** Customer wallet (liability goes down), **Credit** Company bank account (asset goes down). Hold released. |
| Bank Failed | Hold released. No ledger entry. |

## 6. Acceptance criteria

| ID | Criterion |
|---|---|
| AC-WD-01 | A withdrawal larger than the available balance is rejected, and nothing is saved. |
| AC-WD-02 | A valid withdrawal creates a Pending transaction, a hold and one outbox message, in one atomic step. The balance stays the same; the available balance drops by the amount. |
| AC-WD-03 | With 100 EGP and a Pending withdrawal of 70 EGP, a P2P transfer of 30 EGP succeeds and one of 31 EGP is rejected. |
| AC-WD-04 | On bank Approved, the transaction becomes Completed, the balance drops by the amount, the hold is gone, and the company bank account drops by the amount. |
| AC-WD-05 | On bank Failed, the transaction becomes Failed, the hold is released, and the available balance returns to its value before the request. |
| AC-WD-06 | If the worker sends the same withdrawal to the bank twice, the bank processes it only once. |
| AC-WD-07 | A repeated webhook changes nothing the second time. |
| AC-WD-08 | If the webhook is lost, reconciliation later sets the bank's status and the matching ledger entries / hold release. |
| AC-WD-09 | If the bank is still unreachable after the last attempt, the transaction becomes Failed, the hold is released, and the result says to try again. |
| AC-WD-10 | A withdrawal without a confirmed identity is rejected, and nothing is saved. |
| AC-WD-11 | The saved transaction shows which branch made it and that the identity was confirmed. |
