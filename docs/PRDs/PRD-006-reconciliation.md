# PRD-006: Reconciliation

- **Status:** Approved by the owner (2026-12-27)
- **Date:** 2026-12-18 (revised 2026-12-18)
- **Related:** [PRD-005](PRD-005-bank-simulator.md), [TDR-011](../TDRs/TDR-011-reconciliation-job.md)

## 1. Why

The bank's result can get lost on the way (the webhook fails, our app is down) or a failure can happen in the middle,
so our record can differ from the bank's. A **reconciliation job** runs periodically and makes our transactions match
the bank's records. **(Agreed)**

## 2. The main rule: the bank is the source of truth

If our status differs from the bank's, **we change our status to exactly the bank's status**, including transactions
that are already **Completed** or **Failed**. **(Agreed)**

Each change also corrects the money (ledger entries / holds), so the balances match the new status. Corrections are
new ledger entries; nothing is edited or deleted. **(Agreed: BR-07)**

**One exception (Agreed):** if the correction would take more than the customer's **available balance** (they already
spent the money), it is **not applied automatically**. Our status and the money stay as they are, and a
**discrepancy** is recorded for a person to handle. A wallet never goes below zero.

## 3. What it checks

| ID | Situation | Action | Tag |
|---|---|---|---|
| RC-01 | Our transaction is **Pending**, and the bank has a final status (e.g. a lost webhook). | Apply the bank's status, exactly as if the webhook had arrived. | Agreed |
| RC-02 | Our transaction is **Completed / Failed**, and the bank's final status is different. | **Change our status to the bank's** and post the correcting ledger entries (§4), except when the customer has already spent the money (§2). | Agreed |
| RC-03 | Our transaction is Pending, and the bank is still Pending. | Nothing; check again next run. | Derived |
| RC-04 | The bank has **no record** of a request we sent. | Record a **discrepancy** for a person. Not when we marked it Failed because the bank couldn't be reached: then "no record" is what we expect, and both sides agree. | Agreed |
| RC-05 | We are Completed / Failed, but the bank says **Pending**. | Don't change it; record a discrepancy. A person handles it, and later runs skip it (RC-R5). | Agreed |
| RC-06 | P2P transfers are not reconciled (the bank isn't involved). | n/a | Derived |

## 4. Money corrections when a finished status changes (Agreed)

| Operation | Change | Correction |
|---|---|---|
| Top-up | Completed → Failed | Reverse the credit: Debit customer wallet, Credit company bank account. |
| Top-up | Failed → Completed | Credit now: Debit company bank account, Credit customer wallet. |
| Withdraw | Completed → Failed | Give the money back: Debit company bank account, Credit customer wallet. |
| Withdraw | Failed → Completed | Take the money now: Debit customer wallet, Credit company bank account. |
| Any | Pending → Completed / Failed | Normal result handling (release the hold, post entries) as in PRD-002 / PRD-003. |

Two of these **take money** from the wallet: top-up Completed → Failed, and withdraw Failed → Completed. Only these two
can be stopped by the exception in §2.

**The cash is a separate problem.** These corrections fix the balance, but by then cash has already changed hands at the
branch (or was given back). Example: a withdrawal is Completed and the customer takes the cash; the bank later says
Failed, so the correction puts the money back in the wallet, and the customer now has both.

**How it is settled (Agreed):** the automatic correction stays, and every corrected finished top-up or withdrawal also
goes on a **list in the admin area**. A person settles the cash with the customer, then marks it as handled.

## 5. Rules

| ID | Rule | Tag |
|---|---|---|
| RC-R1 | Our status always follows the bank's final status. | Agreed |
| RC-R2 | Applying a result found by reconciliation is safe even if the webhook arrives at the same moment: the money moves **once**. | Derived |
| RC-R3 | Every correction is recorded: transaction, old status, new status, when, and which run did it. | Agreed |
| RC-R4 | Every run is recorded (start, end, how many checked, corrected, discrepancies). | Agreed |
| RC-R5 | A transaction has at most **one discrepancy**. Once it has one, a person is responsible for it: later runs don't add another and don't correct that transaction automatically, not even after it is marked as handled. | Agreed |

## 6. Schedule

| Setting | Value | Tag |
|---|---|---|
| How often it runs | Every **5 minutes** | Agreed |
| When a Pending transaction counts as "stuck" | After **2 minutes** | Agreed |
| How far back finished transactions are compared | Last **7 days** | Agreed |

Why 2 minutes: a customer may be waiting at the branch for the result. With 2 minutes, a lost webhook is fixed within
about 7 minutes at most (2 + 5). Checking early is harmless: if the bank is still working, it answers Pending and
nothing changes.

## 7. Acceptance criteria

| ID | Criterion |
|---|---|
| AC-RC-01 | A top-up whose webhook failed (simulator "Webhook fails") gets the bank's status after the next run, with the correct ledger entries. |
| AC-RC-02 | A withdrawal whose webhook failed gets the bank's status after the next run; the hold is released and, if Approved, the ledger entries are posted. |
| AC-RC-03 | A Completed top-up that the bank changes to Failed (simulator "Change a stored status") becomes Failed after the next run, and the credit is reversed. |
| AC-RC-04 | A Failed withdrawal that the bank shows as Approved becomes Completed after the next run, and the wallet is debited. |
| AC-RC-05 | If the webhook and reconciliation deliver the same result at the same time, the ledger has the entries only once. |
| AC-RC-06 | Each correction and each run leaves a record. |
| AC-RC-07 | A Completed top-up of 100 EGP that the bank changes to Failed, when the customer has only 40 EGP available: status and balance don't change, and one open discrepancy is recorded, even after several runs. |
| AC-RC-08 | A transaction that Failed because the bank couldn't be reached, and that the bank has no record of, creates no discrepancy. |
| AC-RC-09 | Every correction of a finished top-up or withdrawal appears on the admin's list as "cash not settled" until an admin marks it as handled. |
