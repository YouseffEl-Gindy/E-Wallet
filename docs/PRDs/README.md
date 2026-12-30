# PRDs: Product Requirement Documents

Business decisions and how the product behaves. No technology choices live here (those are in [`../TDRs`](../TDRs/README.md)).

Status tags (**Agreed / Proposed / Derived / Open**) are explained in [`../README.md`](../README.md#status-tags-used-in-every-document).

| ID | Document | Summary |
|---|---|---|
| PRD-001 | [E-Wallet overview](PRD-001-e-wallet-overview.md) | Purpose, actors, the three operations, cross-cutting business rules, transaction statuses, scope. |
| PRD-002 | [Top-up](PRD-002-top-up.md) | Customer gives cash to a branch; the branch adds it to the wallet. |
| PRD-003 | [Withdraw](PRD-003-withdraw.md) | Customer takes cash out of the wallet at a branch. |
| PRD-004 | [P2P transfer](PRD-004-p2p-transfer.md) | Customer sends money to another customer's wallet. |
| PRD-005 | [Bank simulator](PRD-005-bank-simulator.md) | The simulated bank, and the answers we choose for it (scenarios, delay, webhooks). |
| PRD-006 | [Reconciliation](PRD-006-reconciliation.md) | Periodic check that changes our transactions to match the bank's records. |
| PRD-007 | [Accounts and web app](PRD-007-accounts-and-web-app.md) | Sign-up and login by phone number, roles, and the single web app for customers, branches and admins. |

## Acceptance criteria convention

Every PRD lists acceptance criteria with IDs (e.g. `AC-TU-01`). Each one becomes at least one automated test
during implementation. A feature is not done until all its acceptance criteria have passing tests.
