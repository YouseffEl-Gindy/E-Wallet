# E-Wallet: Documentation

This project is **spec-driven**: the documents in this folder are the source of truth.
No code is written until these documents are reviewed and approved.

**The product in one line:** a telecom-style mobile wallet on the customer's phone number (like Vodafone Cash).
Customers cash in and cash out at company branches; the company keeps the money in its single bank account and owes
each customer their wallet balance. Customers sign up and use it in a web app. See [PRD-001](PRDs/PRD-001-e-wallet-overview.md).

## Folder map

| Folder | What lives here |
|---|---|
| [`PRDs/`](PRDs/README.md) | **Product Requirement Documents**: business rules, what the product does, and how each operation behaves. |
| [`TDRs/`](TDRs/README.md) | **Technical Decision Records**: every technical decision, the reason for it, and the alternatives we rejected. |
| [`engineering/`](engineering/architecture.md) | **Architecture**: C4 diagrams (Context → Container → Component), modules, main flows, failure handling. |
| `engineering/tasks/` | **Tasks**: one folder per task (`T001/task.md`, `T002/task.md`...). The plan and its order: [tasks/README.md](engineering/tasks/README.md). |

## How we work on a task

Four skills in `.claude/skills/`, used in this order:

| Step | Command | Result |
|---|---|---|
| 1 | `/plan-new-task <what you want>` | `task.md` with What, Why, How, acceptance criteria and open questions |
| 2 | `/implement-task T001` | Code and tests. Doesn't start until every earlier task is Done on main and the open questions are 0 |
| 3 | `/code-review-task T001` | Findings on correctness, architecture and coding standards. Asks the owner what to fix, fixes it and reviews again, until no "Must fix" or "Should fix" is open |
| 4 | `/finalize-task T001` | Pull request, CI checks, and merge if GitHub allows it. Doesn't start while a "Must fix" or "Should fix" is open |

## Status tags used in every document

| Tag | Meaning |
|---|---|
| **Agreed** | Stated directly by the product owner. Changing it needs the owner's decision. |
| **Proposed** | A design suggestion that makes an *Agreed* requirement work. **Not final until the owner approves it.** |
| **Derived** | A rule that follows necessarily from an Agreed rule (e.g. "amount must be positive"). Listed so the owner can confirm it. |
| **Open** | Not decided. Nothing is assumed. Listed in the table below. |

## Open questions

New points that are not agreed yet are added here.
IDs stay stable; answered questions are kept (marked **Resolved**) so references still work.

### Still open

None. All the proposed details were approved too (2026-12-27).

### Resolved

| ID | Question | Answer | Date |
|---|---|---|---|
| OQ-01 | Currency? | **EGP only.** | 2026-12-27 |
| OQ-02 | How do customers sign up and log in? | With the **phone number**: normal sign-up and login, with authentication and authorization. Details: OQ-29, OQ-30. | 2026-12-27 |
| OQ-03 | How is a wallet created? | **Through the app**, not at a branch. One wallet per phone number. | 2026-12-27 |
| OQ-04 | Limits? | Per operation: minimum **1 EGP**, maximum **50,000 EGP**, for top-up, withdraw and P2P. No other limits. | 2026-12-27 |
| OQ-05 | Fees? | **None** for now; maybe later. | 2026-12-27 |
| OQ-06 | Which bank account does the money come from / go to? | Customers have **no bank accounts**. The bank holds **one account: the company's**. Cash moves at branches. | 2026-12-18 |
| OQ-07 | Repeated idempotency key? | The second request is **rejected**. The response format is in TDR-006. | 2026-12-27 |
| OQ-08 | Does receiving a P2P count for the one-operation-at-a-time rule? | No longer applies: that rule was **replaced** by holds (BR-05). | 2026-12-18 |
| OQ-09 | Does the worker retry forever? | **No.** After a limited number of attempts the operation is **Failed**, and the customer is asked to do it again. The number: **5 attempts**, about 1 to 2 minutes (TDR-009). | 2026-12-27 |
| OQ-10 | The bank answers Failed: retry? | **No retry.** The operation is Failed. | 2026-12-27 |
| OQ-11 | How does the simulator choose its answer? | **We choose it** through options (scenarios); it doesn't depend on the request. | 2026-12-18 |
| OQ-12 | Webhook delay in the simulator? | **An option we choose** in the simulator. Default: 5 seconds. | 2026-12-27 |
| OQ-13 | Reconciliation timing? | Every **5 minutes**. "Stuck" after 2 minutes, compare the last 7 days (PRD-006 §6). | 2026-12-27 |
| OQ-14 | Reconciliation finds a finished transaction differing from the bank: fix or flag? | **Fix**: our status is changed to the bank's status. Exception: OQ-25. | 2026-12-18 |
| OQ-15 | Notifications? | **None** of any kind. The customer keeps the app open to see the result. | 2026-12-27 |
| OQ-16 | Which apps? | **One web app** with a customer area, a branch area and an admin area. Details: OQ-27, OQ-28. | 2026-12-27 |
| OQ-17 | SQL Server for local development? | **Installed locally**, managed with SSMS. | 2026-12-27 |
| OQ-18 | Are requests rejected by validation saved? | **No**, just rejected. They are not "Failed". | 2026-12-27 |
| OQ-19 | Can a Pending operation be cancelled? | **No**, not by the customer and not by the branch. | 2026-12-27 |
| OQ-20 | How are branches identified? | Each branch has its **own API credential**; the branch ID is saved on the transaction. | 2026-12-27 |
| OQ-21 | How does the branch check the customer's identity? | A **person** does it: the employee compares the ID card with the number in the system and marks confirmed or not. Not confirmed = no withdrawal. | 2026-12-27 |
| OQ-22 | When does cash change hands? | Withdrawal: **only after Completed**. Failed top-up: the branch **gives the cash back**. | 2026-12-27 |
| OQ-23 | Can P2P be Pending? | **No**, it completes instantly. | 2026-12-27 |
| OQ-24 | How long does a chosen scenario apply? | **Until we change it.** Default: Pending → Approved. | 2026-12-27 |
| OQ-25 | A correction needs money the customer already spent? | **Option B:** it is not applied automatically; a discrepancy is recorded for a person. | 2026-12-27 |
| OQ-26 | Cash after a correction? | The automatic correction **stays**. Every corrected top-up or withdrawal also goes on a list in the admin area, and a person settles the cash with the customer. | 2026-12-27 |
| OQ-27 | Where does the branch employee work? | In a **third area (branch)** of the same web app. | 2026-12-27 |
| OQ-28 | What can the admin do? | See all transactions, discrepancies and corrections; mark them as handled; add and disable branches. **Never change a balance directly.** | 2026-12-27 |
| OQ-29 | National ID number? | **Required at sign-up**, and **one wallet per national ID**. | 2026-12-27 |
| OQ-30 | Check that the phone number belongs to the person? | **Not in the first version**: phone number + password, no SMS code. It **must be added before real use**. | 2026-12-27 |

## Review log

| Date | Change | Documents |
|---|---|---|
| 2026-12-18 | First draft. | All |
| 2026-12-18 | **Owner review:** the product is a telecom-style mobile wallet on a phone number; **branches** call the API for top-up (cash in) and withdraw (cash out); the bank has one company account; wallet = company liability, bank account = company asset, ledger total 0. | PRD-001, 002, 003, TDR-005, architecture |
| 2026-12-18 | **Owner review:** "one operation at a time" **replaced** by **holds**: Pending debits are held; the customer can keep operating with the available balance. "Withdrawals in transit" account replaced by hold records. | PRD-001, 003, 004, TDR-002, 003, 005, 006 (renamed), 008, 009, architecture |
| 2026-12-18 | **Owner review:** reconciliation **changes our status to the bank's**, even for Completed / Failed, with correcting ledger entries. | PRD-001, 006, TDR-010, 011, architecture |
| 2026-12-18 | **Owner review:** the bank simulator's answers are **chosen by us** (scenarios via a control API), not derived from the amount. | PRD-005, TDR-010, architecture |
| 2026-12-27 | **Owner answered the open questions** (OQ-01 to OQ-25 are all resolved). New: accounts and web app. New questions: OQ-26 to OQ-30. | PRD-001 to 006, **PRD-007 (new)**, TDR-002 to 007, 009, 010, 011, **TDR-013 and TDR-014 (new)**, architecture |
| 2026-12-27 | **Owner approved** the proposals for OQ-26 to OQ-30. No open questions left. | PRD-001, 002, 003, 006, 007, TDR-009, 011, 013, 014, architecture |
| 2026-12-27 | **Owner approved all the remaining Proposed details.** They are now Agreed. | All |
| 2026-12-27 | **Planned [T001](engineering/tasks/T001/task.md)** (project setup). Decided: testing tools, public repository, CI/CD, Azure free hosting as a demo, migrations at startup, `/health` without a login. | **TDR-015 and TDR-016 (new)**, TDR-001, TDR-012, PRD-007, architecture |
| 2026-12-31 | **Planned [T002 to T023](engineering/tasks/README.md)** (top-up, withdraw, P2P, the simulator, reconciliation and the web app). Decided: the simulator runs inside the wallet app and is controlled from the admin area; workers wake up only when needed; API conventions; web app on Vercel, in English; account rules; separate staff login; rare bank errors; RC-05 no longer conflicts with RC-R5. | **TDR-017, TDR-018 and TDR-019 (new)**, PRD-001, 002, 003, 005, 006, 007, TDR-002, 003, 008, 009, 010, 012, 013, 014, 015, 016, architecture |
| 2026-12-31 | **Planned [T024](engineering/tasks/T024/task.md)** (admin page with all transactions), done before T023. Decided: filter by phone number and status. | PRD-007, TDR-014 |
| 2026-12-31 | **Review of [T002](engineering/tasks/T002/task.md).** Written down: a transaction's ID is a GUID, each journal entry stores its UTC time, and database triggers refuse changes to saved entries. | TDR-005, T007 |
| 2027-01-01 | **Review of [T003](engineering/tasks/T003/task.md).** Written down: a transaction has at most one hold. | TDR-005 |
| 2027-01-01 | **Review of [T004](engineering/tasks/T004/task.md).** Decided: a password of only spaces is refused. Written down: the form and the list of the error codes, and the package that saves the users. | PRD-007, TDR-013, TDR-018 |
| 2027-01-01 | **Built [T005](engineering/tasks/T005/task.md).** Decided: closing the browser logs out, a locked account answers 401 with its own code, and a logout ends the sessions on every device (from the review). Written down: the new error codes, and how the web app sends the antiforgery token. | TDR-013, TDR-018, T006 |
| 2027-01-01 | **Built [T006](engineering/tasks/T006/task.md).** Decided: a logout on one computer of a branch logs out all of them, and a disabled branch is told so after the right password. Written down: the new error codes. | TDR-013, TDR-018 |
| 2027-01-01 | **Built [T007](engineering/tasks/T007/task.md).** Decided: an idempotency key must be a GUID. Written down: the new error codes. | TDR-006, TDR-018, architecture |
| 2027-01-01 | **Built [T008](engineering/tasks/T008/task.md).** Decided: a long list continues after the last row instead of using page numbers, and the column for the failure reason is added here instead of in T013. From the review: a transaction that the bank changes to Failed gets the reason "declined by the bank". | TDR-018, T013, T021, architecture |
| 2027-01-01 | **Built [T009](engineering/tasks/T009/task.md).** Decided: Node.js stays at 24, ESLint checks the web app, the Vercel project is made right after the merge, and a typed amount has digits with at most 2 decimals and no commas. | TDR-019, tasks |
| 2027-01-02 | **Built [T010](engineering/tasks/T010/task.md).** Decided: a form switches its button off while it is sent, so a double click sends one request, and the idempotency key protects a repeated send after a lost answer. From the review: a page checks that its user is still the one who is logged in, also right before sending money. | TDR-014, T018 |
| 2027-01-02 | **Built [T011](engineering/tasks/T011/task.md).** Written down: the header and the setting of the bank's secret key, and the new error code. | TDR-017, TDR-018, tasks |
| 2027-01-02 | **Planned [T025](engineering/tasks/T025/task.md)** (a cleanup error never hides a lost connection), done before T012. Decided: an error while cleaning up never replaces the first one, and when everything was saved, the operation counts as done. Written down: what happens when the connection is lost before and during the commit. | TDR-009, architecture, tasks |
| 2027-01-02 | **Built [T025](engineering/tasks/T025/task.md).** From the review: after an unknown commit, an operation with money checks what was saved. Any other answers with an error and is safe to repeat. | TDR-009, architecture |
| 2027-01-02 | **Built [T012](engineering/tasks/T012/task.md).** Written down: the header and the settings of the webhook, and that a try is saved before the webhook is sent. | TDR-010, tasks |
| 2027-01-02 | **Built [T013](engineering/tasks/T013/task.md).** Decided: the database refuses a top-up or withdrawal without a branch, and a transfer with one. | TDR-013, tasks |

## Glossary (short, beginner-friendly)

| Term | Meaning in this project |
|---|---|
| **Branch / outlet** | A company location where customers cash in and cash out. The branch calls the e-wallet API. |
| **Minor units** | The smallest unit of a currency (piasters for EGP). 100.05 EGP is stored as `10005`. |
| **Transaction** | One operation (top-up, withdraw or P2P) with a status: Pending, Completed or Failed. |
| **Ledger (two-sided / double-entry)** | The system of record. Every money movement is at least one debit and one credit that cancel out, so the total is always 0. Nothing is edited or deleted. |
| **Liability / asset** | The wallet balance is a **liability** (the company owes it to the customer). Money in the company's bank account is an **asset**. |
| **Hold** | Money set aside for a Pending operation: still in the balance, but it can't be spent. |
| **Available balance** | Balance − held amounts. The most the customer can spend right now. |
| **Idempotency key** | A unique ID sent with each operation request. A repeated key is rejected, so an operation never runs twice. |
| **Outbox** | A database table where requests for the bank are saved in the same database transaction as the business change, so they are never lost. |
| **Worker** | A background process inside the app that sends outbox requests to the bank one by one. It retries a limited number of times, then the operation is Failed. |
| **Webhook** | An HTTP call the **bank** makes to **us** later, with the final result of a Pending request. |
| **Scenario (simulator)** | The answer we tell the bank simulator to give: Approve, Fail, Pending → Approved, Pending → Failed, Webhook fails, Bank unavailable. |
| **Reconciliation job** | A scheduled task that compares our transactions with the bank's records and changes ours to match the bank. |
| **Discrepancy** | A difference between us and the bank that the system can't fix itself. A person handles it. |
| **Modular monolith** | One deployable application split inside into independent modules with strict boundaries. |
