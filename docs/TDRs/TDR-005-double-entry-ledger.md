# TDR-005: Two-Sided (Double-Entry) Ledger with Holds

- **Status:** Accepted
- **Date:** 2026-12-18 (revised 2026-12-18 after the owner's review, 2026-12-31 and 2027-01-01)
- **Related:** [PRD-001](../PRDs/PRD-001-e-wallet-overview.md), [PRD-002](../PRDs/PRD-002-top-up.md), [PRD-003](../PRDs/PRD-003-withdraw.md), [PRD-004](../PRDs/PRD-004-p2p-transfer.md), [PRD-006](../PRDs/PRD-006-reconciliation.md)

## Context

We need a record of every money movement that can be audited and can never be out of balance. The business model
(Agreed) is: the wallet balance is money the **company owes the customer** (liability), backed by money in the
**company's single bank account** (asset). Example: a 100 EGP deposit → the company owes 100, its bank account is up
100 → the ledger total is **0**.

## Decision

### Agreed
- The **two-sided ledger** is the **system of record**. Every movement has debits = credits, so the ledger totals 0.
- Customer wallet = the company's **liability** to the customer. Company bank account = the company's **asset**.
- Amounts of Pending debits are **held** (still in the balance, but not spendable); the customer can use the rest.

### Chart of accounts (Agreed)

| Account | Kind | Balance rule |
|---|---|---|
| Customer wallet (one per wallet / phone number) | Liability | credits − debits |
| Company bank account (one, system account) | Asset | debits − credits |

(The earlier "Withdrawals in transit" account is removed. Holds replace it, see below.)

### Postings (Agreed)

| Event | Debit | Credit |
|---|---|---|
| Top-up approved | Company bank account | Customer wallet |
| Withdraw approved | Customer wallet | Company bank account |
| P2P transfer | Sender wallet | Recipient wallet |
| Reconciliation corrections | See [PRD-006 §4](../PRDs/PRD-006-reconciliation.md) (always new entries, never edits) | |

There are no fees for now (Agreed), so there is no fee account. Adding fees later means one new account and new postings.

### Holds (Agreed)

A **hold** is not a money movement, so it is **not** a journal entry. It is a separate record:

| Detail | Decision |
|---|---|
| Hold record | Account, transaction ID, amount, status (**Active**, **Captured**, **Released**). A transaction has **at most one hold**, also after that hold is closed; the database refuses a second one. |
| Placed | When a withdrawal is accepted (Pending). |
| Captured | When the bank approves: the journal entry is posted and the hold is closed, in one database transaction. |
| Released | When the bank fails, or can't be reached after the last attempt: the hold is closed, and nothing is posted. |
| Stored on the account row | `Balance` and `HeldAmount`, both updated in the same database transaction as their journal entry / hold. |
| Available balance | `Balance − HeldAmount`. Every debit (withdraw, P2P) is checked against it. |
| Safety nets | Database `CHECK` constraints on customer wallet accounts: `HeldAmount ≥ 0` and `Balance − HeldAmount ≥ 0`. There is no exception, not even for reconciliation: a correction the customer can't cover becomes a discrepancy ([TDR-011](TDR-011-reconciliation-job.md)). |

### Other details (Agreed)

| Detail | Decision |
|---|---|
| Structure | **Account**, **Journal entry** (one posting, linked to one wallet transaction by its ID, a GUID, with the UTC time it was posted), **Entry lines** (account, debit/credit, amount in minor units). |
| Balanced rule | The Ledger module refuses any journal entry whose debits ≠ credits. |
| Immutability | Journal entries are append-only; corrections are new entries. Database triggers refuse every update or delete of a saved entry or line. |
| Verification | `Balance` can always be recomputed from entry lines, and `HeldAmount` from active holds. |

## Consequences

- The ledger shows exactly the agreed model: total customer balances = company bank account (when nothing is
  mid-correction), and the overall total is 0.
- Holds give the customer a clear "balance / held / available" view and let them keep operating while something is Pending.
- A failed withdrawal leaves no ledger noise (only a released hold).

## Alternatives considered

| Option | Why not |
|---|---|
| Move held money to a "withdrawals in transit" ledger account (the first draft) | Works, but the customer's balance drops instead of showing a hold, and every failure needs a reversing entry. Holds match the owner's description better. |
| Single balance column, no ledger | No history, no audit. |
| Balance computed only from entry lines | Correct but slow as history grows; kept as the verification method. |
