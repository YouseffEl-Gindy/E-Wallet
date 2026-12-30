# PRD-004: P2P Transfer

- **Status:** Approved by the owner (2026-12-27)
- **Date:** 2026-12-18 (revised 2026-12-18)
- **Related:** [PRD-001](PRD-001-e-wallet-overview.md), [TDR-005](../TDRs/TDR-005-double-entry-ledger.md), [TDR-006](../TDRs/TDR-006-idempotency-and-concurrency.md)

## 1. User story

As a customer, I want to send money from my wallet to another person's wallet (for example, to pay them).
**(Agreed)**

## 2. Input

| Field | Description | Tag |
|---|---|---|
| Recipient phone number | Wallets live on phone numbers, so the recipient is identified by phone number. | Agreed |
| Amount | Whole number of minor units, from 1 EGP to 50,000 EGP (BR-11), and ≤ the sender's **available** balance. | Agreed / Derived (≤ available) |
| Idempotency key | Unique per request. | Agreed |

The sender must be logged in, and can only send from their own wallet ([PRD-007](PRD-007-accounts-and-web-app.md)).

## 3. Flow (business view)

1. The sender asks to send an amount to a phone number.
2. The system checks: the key was not used before (BR-04), the recipient wallet exists and is not the sender, and the
   amount is valid and ≤ the sender's available balance (BR-12). **(Agreed / Derived)**
3. If a check fails → the request is rejected, and nothing is saved. **(Agreed)**
4. Otherwise, in **one atomic step**: the sender is debited, the recipient is credited, and the transaction is saved
   as **Completed**. **(Agreed: P2P-01)**

## 4. Business rules

| ID | Rule | Tag |
|---|---|---|
| P2P-01 | P2P is internal (no bank), so it completes immediately and is never Pending; it doesn't go through the outbox. | Agreed |
| P2P-02 | Only the **available** balance can be sent: amounts held by the sender's Pending withdrawals can't be used. | Agreed (BR-05) |
| P2P-03 | A customer can't send money to themselves. | Derived |
| P2P-04 | Sender debit and recipient credit happen together; one can't happen without the other. | Derived (double-entry) |

## 5. Ledger effect

| Account | Debit | Credit |
|---|---|---|
| Sender wallet (liability goes down) | amount | |
| Recipient wallet (liability goes up) | | amount |

The company's total liability and its bank account don't change; only who it owes changes.

## 6. Acceptance criteria

| ID | Criterion |
|---|---|
| AC-P2P-01 | A valid transfer moves exactly the amount from sender to recipient and is saved as Completed. |
| AC-P2P-02 | A transfer larger than the sender's available balance is rejected; no balance changes. |
| AC-P2P-03 | A transfer to the sender's own phone number is rejected. |
| AC-P2P-04 | A transfer to a phone number with no wallet is rejected. |
| AC-P2P-05 | A sender with a Pending withdrawal can still send up to the available balance (see AC-WD-03). |
| AC-P2P-06 | A repeated request with the same idempotency key is rejected, and money moves only once. |
