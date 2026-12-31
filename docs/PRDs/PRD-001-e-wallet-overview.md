# PRD-001: E-Wallet Product Overview

- **Status:** Approved by the owner (2026-12-27)
- **Date:** 2026-12-18 (revised 2026-12-18; see [review log](../README.md#review-log))

## 1. Purpose and business model

The e-wallet is a **mobile-money service offered by a company (like a telecom operator)**. The wallet lives on the
customer's **phone number**, like Vodafone Cash in Egypt. Instead of opening a bank account (paperwork, procedures),
a customer simply has a wallet on their phone number. **(Agreed)**

How the money works **(Agreed)**:

- The customer puts cash in at any **company branch / outlet**. There are many more outlets than bank branches, which
  makes the service easy to use.
- The company deposits that money into **its own account at the bank**. The bank has **one account: the company's**.
  Customers have no bank accounts.
- From then on, the **company owes the customer** that amount: it is the customer's wallet balance.
- Example: a customer deposits 100 EGP. The company now **owes the customer 100 EGP** (liability), and the company's
  **bank balance is 100 EGP higher** (asset). In the ledger the two sides cancel out: **the total is 0**.
- On a cash withdrawal at a branch, the company no longer owes the customer that amount, and the company takes that
  money out of its bank account (in its own way). In the system, both the liability and the bank asset go down.

What the customer can do with the wallet:

1. **Top-up (deposit)**: cash in at a branch → wallet balance increases. **(Agreed)**
2. **Withdraw**: cash out at a branch → wallet balance decreases. **(Agreed)**
3. **P2P transfer**: send money from one wallet to another (for example, to pay someone). **(Agreed)**

## 2. Actors

| Actor | Description | Tag |
|---|---|---|
| Customer | Owns a wallet on their phone number. Starts P2P transfers; goes to a branch for top-up and withdraw. | Agreed |
| Branch / outlet | A company outlet. **The branch (not the customer) calls the e-wallet API** to deposit cash into a customer's wallet or to withdraw from it. | Agreed |
| Bank | External system holding the **company's single account**. **Simulated for now**, with answers chosen by us (see [PRD-005](PRD-005-bank-simulator.md)). | Agreed |
| Worker | Background process that sends queued requests to the bank one by one and retries on failure. | Agreed |
| Reconciliation job | Scheduled process that compares our transactions with the bank's records and corrects ours to match the bank. | Agreed |
| Admin | Uses the same web app as the customer, in an admin area. Looks at problems the system can't fix itself. Sees all transactions, discrepancies and corrections, marks them as handled, and manages branches. Can't change a balance directly. | Agreed |

## 3. Capabilities

| Capability | Started by | Tag | Details |
|---|---|---|---|
| Top-up (cash in) | Branch, through the e-wallet API | Agreed | [PRD-002](PRD-002-top-up.md) |
| Withdraw (cash out) | Branch, through the e-wallet API | Agreed | [PRD-003](PRD-003-withdraw.md) |
| P2P transfer | Customer | Agreed | [PRD-004](PRD-004-p2p-transfer.md) |
| Sign up, log in, get a wallet | Customer, in the app (not at a branch) | Agreed | [PRD-007](PRD-007-accounts-and-web-app.md) |
| View a transaction's status | Customer / branch | Agreed | §5 |
| View balance (total, held, available) | Customer | Derived (needed by the holds rule BR-05; confirm) | |
| View transaction history | Customer | Agreed | Own top-ups, withdrawals and transfers, including received ones, with the other person's phone number; newest first, 20 at a time |

## 4. Business rules that apply to every operation

| ID | Rule | Tag |
|---|---|---|
| BR-01 | **Money is never stored as a fraction.** Amounts are stored as a whole number of minor units. 100.05 EGP (100 pounds and 5 piasters) is stored as **10,005**. | Agreed |
| BR-02 | **Money is displayed in normal form.** 10,005 is shown as "100.05 EGP": pounds = amount ÷ 100, piasters = remainder, always 2 digits. | Agreed |
| BR-03 | **Every operation is a Transaction** with status **Pending, Completed or Failed** (§5). | Agreed |
| BR-04 | **Idempotency key.** Every operation request carries a unique key. A request with a key already used is **rejected**, so the same operation never runs twice. | Agreed |
| BR-05 | **Pending amounts are held.** While an operation that takes money out of the wallet is Pending, its amount is **held**: it stays in the wallet but can't be spent. The customer **can** start other operations at the same time, using only the **available balance** (balance − held). | Agreed (replaces the earlier "one operation at a time" rule) |
| BR-06 | **Money from a Pending top-up is not usable yet.** It reaches the wallet only when the top-up is Completed. | Agreed |
| BR-07 | **The wallet is a liability of the company; the company's bank account is its asset.** Every money movement is recorded in the two-sided (double-entry) ledger, the system of record, and the ledger always totals 0. Ledger records are never edited or deleted; corrections are new records. | Agreed |
| BR-08 | **Bank communication must never be lost.** Requests for the bank are queued (outbox) and sent one by one by a worker. If the bank can't be reached, the worker retries a **limited number of times**; after the last attempt the operation becomes **Failed** and the customer is asked to do it again ([TDR-009](../TDRs/TDR-009-retry-and-fault-tolerance.md)). | Agreed |
| BR-09 | **The bank answers later.** The final result of a request can arrive later through a webhook. | Agreed |
| BR-10 | **The bank is the source of truth.** If reconciliation finds that the bank's status differs from ours, **our status is changed to match the bank's**, even for a Completed or Failed transaction. **One exception:** if the change would take money the customer has already spent, nothing is changed automatically, and a discrepancy is recorded for a person. | Agreed |
| BR-11 | **Limits per operation:** minimum **1 EGP** (100 minor units), maximum **50,000 EGP** (5,000,000 minor units). The same limits apply to top-up, withdraw and P2P. There are no daily, monthly or maximum-balance limits. | Agreed |
| BR-12 | An operation that takes money out of a wallet can't exceed the **available** balance. | Derived (from BR-05) |
| BR-13 | Apart from a reconciliation correction (BR-10), Completed and Failed are final: a late or repeated webhook doesn't change them. | Agreed |
| BR-14 | Requests rejected by validation (e.g. not enough available balance, repeated key) are answered with an error and **not** saved as transactions. They are "rejected", not "Failed". | Agreed |
| BR-15 | One phone number has one wallet, and one national ID has one wallet. | Agreed |
| BR-16 | The only currency is the **Egyptian pound (EGP)**. | Agreed |
| BR-17 | There are **no fees** for now. They may be added later. | Agreed |
| BR-18 | Nobody (customer or branch) can cancel a Pending operation. | Agreed |
| BR-19 | The system sends **no notifications** of any kind for now. The customer keeps the app open to see the result. | Agreed |

## 5. Transaction status lifecycle

```mermaid
stateDiagram-v2
    [*] --> Pending : top-up / withdraw accepted
    [*] --> Completed : P2P (no bank involved)
    Pending --> Completed : bank approved
    Pending --> Failed : bank failed, or attempts used up
    Completed --> Failed : reconciliation, bank says Failed
    Failed --> Completed : reconciliation, bank says Approved
```

| Status | Meaning | Tag |
|---|---|---|
| Pending | Accepted, waiting for the bank's final answer. For a withdrawal, the amount is held (BR-05). For a top-up, the money is not in the wallet yet (BR-06). | Agreed |
| Completed | Finished successfully; the money movement is in the ledger. | Agreed |
| Failed | Did not happen: the bank declined it, or the bank couldn't be reached after all attempts. Any held amount is released. To try again, a **new** operation (with a new idempotency key) is made. | Agreed |

Completed ↔ Failed changes happen **only** through reconciliation, to match the bank (BR-10).

## 6. Scope

### In scope (this phase)
- Documentation only. **No code.** (Agreed)
- When code starts: accounts (sign-up, login, roles), one web app for customers, branches and admins, e-wallet API for branches
  (top-up, withdraw) and customers (P2P, status, balance), ledger with holds, outbox + worker, webhook handling, reconciliation, bank simulator. (Agreed)

### Out of scope (for now)
| Item | Tag |
|---|---|
| A real bank API (a simulator is used). | Agreed |
| A message broker (maybe in the future). | Agreed |
| Paying bills / merchants. Paying someone is done with a P2P transfer. | Derived (from the owner's explanation; confirm) |
| Fees, notifications, other currencies, daily or monthly limits. | Agreed |
| Checking the phone number with an SMS code. **Must be added before real use.** | Agreed |

## 7. Acceptance criteria (cross-cutting)

| ID | Criterion |
|---|---|
| AC-GEN-01 | 100.05 EGP is stored as the integer 10005 and displayed as "100.05". No floating-point type is used for money anywhere. |
| AC-GEN-02 | A request with an idempotency key already used for the same wallet is rejected; no new transaction, hold or ledger entry is created. |
| AC-GEN-03 | While a withdrawal of X is Pending, the available balance is lower by X, and the total balance doesn't change. |
| AC-GEN-04 | While a withdrawal is Pending, the customer can still make another withdrawal or P2P transfer up to the available balance; anything above it is rejected. |
| AC-GEN-05 | The amount of a Pending top-up is not in the balance and can't be spent. |
| AC-GEN-06 | After every operation, the sum of all ledger accounts is 0 (total debits = total credits). |
| AC-GEN-07 | Two debit requests for the same wallet sent at the same moment can never together spend more than the available balance. |
| AC-GEN-08 | A late or repeated webhook never changes a Completed or Failed transaction; only reconciliation can, to match the bank. |
| AC-GEN-09 | For top-up, withdraw and P2P: 1.00 EGP and 50,000.00 EGP are accepted; 0.99 EGP and 50,000.01 EGP are rejected, and nothing is saved. |
