# E-Wallet: Architecture

- **Status:** Approved by the owner (2026-12-27)
- **Date:** 2026-12-18 (revised 2026-12-31; see [review log](../README.md#review-log))
- **Style:** Modular monolith (**Agreed**, [TDR-003](../TDRs/TDR-003-modular-monolith.md))
- **Model:** C4: Level 1 Context → Level 2 Containers → Level 3 Components. Level 4 (code) comes with the implementation.

Everything here comes from the [PRDs](../PRDs/README.md) and [TDRs](../TDRs/README.md).

---

## 1. Business model in one picture (Agreed)

A telecom-style mobile wallet on the customer's **phone number**. Customers cash in and cash out at **company
branches**; the company keeps the money in **its single bank account** and **owes** each customer their wallet balance.

| Event | Company owes customers (liability) | Company bank account (asset) | Ledger total |
|---|---|---|---|
| Customer deposits 100 EGP at a branch | +100 | +100 | 0 |
| Customer A sends 30 EGP to B (P2P) | A −30, B +30 (total unchanged) | unchanged | 0 |
| Customer withdraws 50 EGP cash at a branch | −50 | −50 | 0 |

---

## 2. Architectural principles

| # | Principle | Source |
|---|---|---|
| P1 | Money is an integer number of minor units, everywhere. | TDR-004 (Agreed) |
| P2 | The double-entry ledger is the system of record; append-only; total is always 0. | TDR-005 (Agreed) |
| P3 | Pending debits are **held**; every debit is checked against the **available** balance. | TDR-005, TDR-006 (Agreed) |
| P4 | Anything that talks to the bank goes through the outbox; nothing is lost on a crash. | TDR-007 (Agreed) |
| P5 | The bank is the source of truth: reconciliation makes our status match the bank's, unless the customer already spent the money (then a person decides). | TDR-011 (Agreed) |
| P6 | Bank results from the worker and webhooks go through **one** idempotent path (`ApplyBankResult`) that only changes a still-Pending transaction. | TDR-009 (Agreed) |
| P7 | Critical rules are enforced by the database too (unique idempotency keys, available balance ≥ 0). | TDR-002, TDR-006 (Agreed) |
| P8 | Modules talk only through public contracts, in-process; each owns its schema. | TDR-003 (Agreed) |
| P9 | .NET only for now: no broker, no external scheduler. | TDR-008 (Agreed constraint) |
| P10 | Every request is authenticated, and a user only reaches what their role allows. | TDR-013 (Agreed) |

---

## 3. Level 1: System Context

```mermaid
flowchart LR
    customer["👤 Customer<br/><i>Person</i><br/>Wallet on their phone number;<br/>sends P2P, checks balance"]
    branch["🏪 Company branch / outlet<br/><i>Person / branch system</i><br/>Takes cash in, pays cash out,<br/>checks the ID card"]
    admin["👤 Admin<br/><i>Person</i><br/>Handles what the system<br/>can't fix itself"]
    wallet["🟦 E-Wallet System<br/><i>Software system (ours)</i><br/>Wallets, transactions,<br/>ledger with holds"]
    bank["⬜ Bank<br/><i>External system</i><br/>Holds the company's single account.<br/>Simulated for now"]

    customer -- "Cash in / cash out<br/>(in person)" --> branch
    branch -- "Top-up / withdraw requests<br/>(HTTPS, JSON)" --> wallet
    customer -- "Sign up, log in, P2P,<br/>status, balance" --> wallet
    admin -- "Admin area" --> wallet
    wallet -- "Deposit / withdrawal on the<br/>company account, status lookups" --> bank
    bank -- "Webhook: final result<br/>of Pending requests" --> wallet
```

| Element | Notes |
|---|---|
| Customer | Signs up and logs in with their phone number, in the web app (Agreed). |
| Admin | Uses the same web app, in an admin area: sees everything, handles discrepancies and corrections, manages branches. Can't change a balance directly (Agreed). |
| Branch | **Calls the e-wallet API** for top-up and withdraw (Agreed). Each branch has its own credential, and works in the branch area of the web app (Agreed). |
| Bank | External; for now the **Bank Simulator**, whose answers we choose (PRD-005, TDR-010). |

---

## 4. Level 2: Containers

```mermaid
flowchart TB
    users["👤 Customer, Branch, Admin<br/>(browser)"]

    subgraph walletSys["E-Wallet System"]
        web["🟦 Web App<br/><i>Next.js</i><br/>One app: customer, branch<br/>and admin areas"]
        subgraph process["One process (Azure App Service)"]
            api["🟦 Wallet Host<br/><i>ASP.NET Core, .NET</i><br/>HTTP API + all modules +<br/>background workers<br/>(OutboxDispatcher, ReconciliationJob)"]
            sim["⬜ Bank Simulator (plays the external bank)<br/><i>ASP.NET Core, .NET</i><br/>Answers per chosen scenario,<br/>delayed webhooks"]
        end
        walletDb[("🗄 Wallet DB<br/><i>SQL Server</i><br/>One schema per module, and<br/>bank_simulator for the bank's records")]
    end

    users -- "HTTPS" --> web
    web -- "HTTPS / JSON" --> api
    api -- "EF Core / SQL" --> walletDb
    api -- "HTTPS + secret key:<br/>create request, get status" --> sim
    sim -- "HTTPS webhook<br/>(HMAC signed)" --> api
    sim -- "EF Core / SQL<br/>(own schema only)" --> walletDb
    web -- "Control API (admin only):<br/>set scenario, change stored status" --> sim
```

| Container | Technology | Responsibility | Source |
|---|---|---|---|
| Web App | Next.js, React, TypeScript, Tailwind | One app with a customer area, a branch area and an admin area. Has no business rules of its own; it only calls the API. | TDR-014, TDR-019 |
| Wallet Host | ASP.NET Core (.NET 10) | The modular monolith: HTTP API for branches and customers, all modules, background workers. One process. | TDR-001, TDR-003, TDR-008 |
| Wallet DB | SQL Server | All wallet data; one schema per module; the outbox lives here too. | TDR-002 |
| Bank Simulator | ASP.NET Core, its own project, running inside the Wallet Host process | Plays the bank. **Answers according to the scenario we choose** through its control API; sends delayed webhooks; answers status lookups. Its records (requests, statuses, scheduled webhooks, current scenario) are in the schema `bank_simulator`. The wallet reaches it by HTTP only. | TDR-010, TDR-017 |

### 4.1 Deployment (demo)

| Piece | Where it runs |
|---|---|
| Web App | Vercel, free plan. It passes every `/api` call through to the Wallet Host. |
| Wallet Host, with the Bank Simulator inside | Azure App Service, Free plan. It sleeps after 20 minutes without requests, and the background workers stop with it until the next request. |
| Wallet DB | Azure SQL Database, free offer. The Host logs in with a managed identity, with no password. |
| Delivery | GitHub Actions tests every pull request, and deploys the Wallet Host after every merge to `main`. Vercel publishes the web app after the same merge. |

The simulator is added by T011 and the web app by T009. Limits and reasons: [TDR-016](../TDRs/TDR-016-repository-ci-and-hosting.md), [TDR-017](../TDRs/TDR-017-bank-simulator-inside-the-wallet-app.md), [TDR-019](../TDRs/TDR-019-web-app-hosting-and-tools.md).

---

## 5. Level 3: Components (modules inside the Wallet Host)

```mermaid
flowchart TB
    callers["Web App"]
    bankExt["Bank Simulator"]

    subgraph host["Wallet Host (ASP.NET Core)"]
        httpApi["HTTP API endpoints (each module owns its own)<br/>branch: top-up, withdraw<br/>customer: P2P, status, balance<br/>admin area"]
        webhookEp["Webhook endpoint<br/>(in BankIntegration)"]

        subgraph modules["Modules (talk only via Contracts)"]
            identity["Identity<br/>sign-up, login, roles,<br/>branch credentials"]
            wallets["Wallets<br/>phone number → wallet → ledger account"]
            transactions["Transactions<br/>use cases, status machine,<br/>idempotency, ApplyBankResult,<br/>CorrectToBankStatus"]
            ledger["Ledger<br/>accounts, holds, journal entries,<br/>balance / held / available"]
            bankInt["BankIntegration<br/>Outbox, OutboxDispatcher (worker),<br/>IBankClient, webhook handling"]
            recon["Reconciliation<br/>ReconciliationJob (worker),<br/>runs, corrections, discrepancies"]
        end

        uow["Shared: Unit of Work<br/>(one connection + transaction per operation)"]
    end

    db[("Wallet DB")]

    callers --> httpApi
    httpApi --> identity
    identity -- "create wallet at sign-up" --> wallets
    httpApi --> transactions
    httpApi --> wallets
    transactions --> wallets
    transactions --> ledger
    transactions --> bankInt
    bankExt --> webhookEp
    webhookEp --> bankInt
    bankInt -- "ApplyBankResult" --> transactions
    bankInt -- "HTTP" --> bankExt
    recon -- "get bank status" --> bankInt
    recon -- "ApplyBankResult /<br/>CorrectToBankStatus" --> transactions
    modules --- uow
    uow --> db
```

### 5.1 Module catalog

| Module | Owns (schema → main tables, conceptual) | Exposes (contract) | Uses |
|---|---|---|---|
| **Identity** | `identity` → Users (phone number, password hash, national ID number, role), Branches (credential) | Sign up, log in, who is calling and with which role, national ID lookup for branches | Wallets (create the wallet) |
| **Wallets** | `wallets` → Wallets (phone number, ledger account ID) | Create a wallet, find a wallet by phone number or by ID, phone numbers of wallets | Ledger (create the wallet's account, get its balance), Identity (only the names of the roles) |
| **Transactions** | `transactions` → Transactions (wallet, type, amount, status, failure reason, idempotency key, branch ID, identity confirmed, bank reference, timestamps) | Start top-up / withdraw / P2P, get status/history, **ApplyBankResult**, **CorrectToBankStatus** | Wallets, Ledger, BankIntegration, Identity (only the names of the roles) |
| **Ledger** | `ledger` → Accounts (Balance, HeldAmount), Holds, JournalEntries, EntryLines | Place / capture / release a hold, post a balanced journal entry, get balance / held / available | (none) |
| **BankIntegration** | `bank` → OutboxMessages, ReceivedWebhooks | Enqueue a bank request (in the caller's transaction), get bank status | Transactions (ApplyBankResult) |
| **Reconciliation** | `reconciliation` → Runs, Corrections, Discrepancies | Lists of corrections and discrepancies for the admin area, mark them as handled | Transactions, BankIntegration |

Transactions ↔ BankIntegration call each other; each references only the other's **Contracts** project, so there is no
project-reference cycle.

### 5.2 Background workers

| Worker | Module | Technology | Does |
|---|---|---|---|
| OutboxDispatcher | BankIntegration | `BackgroundService`, woken when needed | Sends due outbox messages to the bank one by one; up to 5 attempts, then Failed (TDR-008, TDR-009). |
| ReconciliationJob | Reconciliation | `BackgroundService` + `PeriodicTimer` | Resolves stuck Pending transactions; corrects finished ones to the bank's status (TDR-011). |
| WebhookSender (in Bank Simulator) | n/a | `BackgroundService`, woken when needed | Sends delayed webhooks, unless the scenario is "Webhook fails" (TDR-010). |

---

## 6. Transaction state machine

```mermaid
stateDiagram-v2
    [*] --> Pending : top-up / withdraw accepted (+ outbox message, + hold for withdraw)
    [*] --> Completed : P2P (single DB transaction)
    Pending --> Completed : ApplyBankResult(Approved)
    Pending --> Failed : ApplyBankResult(Failed), or bank unreachable after the last attempt
    Completed --> Failed : CorrectToBankStatus (reconciliation)
    Failed --> Completed : CorrectToBankStatus (reconciliation)
```

- `ApplyBankResult` (worker, webhook, reconciliation for Pending): changes the transaction **only where status =
  Pending**, and in the same database transaction captures/releases the hold and posts the ledger entries. The first
  caller wins; later ones change nothing.
- When the worker gives up after its last attempt, it uses the same path with Failed and the reason "bank unreachable".
- `CorrectToBankStatus` (reconciliation only): changes a finished transaction to the bank's status, posts the
  correcting entries and writes a correction record, all in one database transaction (TDR-011).

---

## 7. Key flows

### 7.1 Top-up at a branch (normal path: Pending, then webhook)

```mermaid
sequenceDiagram
    autonumber
    actor Br as Branch
    participant API as Wallet Host (Transactions)
    participant DB as Wallet DB
    participant W as OutboxDispatcher
    participant B as Bank Simulator

    Br->>API: POST top-up (phone, amountMinor, Idempotency-Key)
    API->>DB: BEGIN, find wallet, insert Transaction(Pending) + OutboxMessage, COMMIT
    API-->>Br: 202 Accepted, Pending, transactionId
    Note over DB: balance unchanged while Pending (BR-06)
    W->>DB: take oldest due outbox message
    W->>B: deposit to company account (reference = transactionId)
    B-->>W: Pending (scenario Pending→Approved)
    W->>DB: mark outbox message Sent, save bankReference
    Note over B: after the chosen delay
    B->>API: webhook (reference, Approved), HMAC signed
    API->>DB: verify, store webhook, BEGIN, Transaction→Completed WHERE Pending,<br/>Dr Company bank account / Cr Customer wallet, COMMIT
    API-->>B: 200 OK
```

If the bank answers **Approved/Failed immediately** (scenario Approve / Fail), the worker calls `ApplyBankResult`
itself, in the same database transaction that marks the message Sent.

### 7.2 Withdraw at a branch (hold, then capture or release)

```mermaid
sequenceDiagram
    autonumber
    actor Br as Branch
    participant API as Wallet Host (Transactions)
    participant DB as Wallet DB
    participant W as OutboxDispatcher
    participant B as Bank Simulator

    Note over Br: employee compares the ID card with the saved number
    Br->>API: POST withdraw (phone, amountMinor, identityConfirmed, Idempotency-Key)
    API->>DB: BEGIN, lock wallet account row, check available ≥ amount
    API->>DB: insert Transaction(Pending) + Hold(Active) (HeldAmount += amount)<br/>+ OutboxMessage, COMMIT
    API-->>Br: 202 Accepted, Pending
    W->>B: withdrawal from company account (reference = transactionId)
    B-->>W: Pending
    W->>DB: mark Sent
    B->>API: webhook (Approved or Failed)
    alt Approved
        API->>DB: Transaction→Completed, capture hold,<br/>Dr Customer wallet / Cr Company bank account
    else Failed
        API->>DB: Transaction→Failed, release hold (no ledger entry)
    end
    Br->>API: get status
    API-->>Br: Completed: hand over the cash / Failed: no cash
```

### 7.3 P2P transfer (synchronous, no bank)

```mermaid
sequenceDiagram
    autonumber
    actor S as Sender
    participant API as Wallet Host (Transactions)
    participant DB as Wallet DB

    S->>API: POST p2p (recipient phone, amountMinor, Idempotency-Key)
    API->>DB: BEGIN, lock both account rows (lowest ID first)
    API->>DB: check key, recipient exists and ≠ sender, sender available ≥ amount
    API->>DB: insert Transaction(Completed)<br/>Dr Sender wallet / Cr Recipient wallet, COMMIT
    API-->>S: 200 OK, Completed
```

### 7.4 Reconciliation: lost webhook and a changed bank record

```mermaid
sequenceDiagram
    autonumber
    participant R as ReconciliationJob
    participant DB as Wallet DB
    participant B as Bank Simulator

    R->>DB: find Pending (Sent) transactions older than threshold
    loop each stuck transaction
        R->>B: get status (reference)
        alt Approved / Failed
            R->>DB: ApplyBankResult (only if still Pending)
        else still Pending
            R->>R: skip, check next run
        else not found
            R->>DB: record Discrepancy
        end
    end
    R->>DB: find Completed / Failed transactions in the look-back window
    loop each finished transaction
        R->>B: get status (reference)
        alt bank's final status differs, balance covers it
            R->>DB: CorrectToBankStatus: new status + correcting entries + Correction record
        else differs, but the customer already spent the money
            R->>DB: record Discrepancy, change nothing
        else bank says Pending / not found
            R->>DB: record Discrepancy
        end
    end
    R->>DB: save Run record (counts)
```

---

## 8. Failure modes and how they are handled

| Failure | What happens | Handled by |
|---|---|---|
| App crashes after the branch's request, before the bank call | Transaction, hold (withdraw) and outbox message were committed together; the worker sends after restart. | Outbox (TDR-007) |
| App crashes after the bank received the request, before marking Sent | Resent with the same reference; the bank detects the duplicate and returns the existing status. | TDR-009, TDR-010 |
| Bank down / timeout / 5xx (scenario "Bank unavailable") | Up to 5 attempts with growing waits (about 1 to 2 minutes). Then one last status check, and if there is no answer the transaction is Failed, the hold is released, and the customer is asked to try again. | TDR-009 |
| We gave up, but the bank had done the operation | Reconciliation finds it and changes our status to the bank's. An admin settles the cash with the customer. | TDR-009, TDR-011 |
| Bank declines (scenario "Fail") | Transaction Failed; for withdraw, the hold is released. | TDR-009 |
| Webhook lost (scenario "Webhook fails") | Transaction stays Pending → reconciliation asks the bank and applies the result. | TDR-011 |
| Bank's record changes after we finished (scenario "Change a stored status") | Reconciliation changes our status to the bank's and posts correcting entries. | TDR-011 |
| Webhook delivered twice, or webhook + reconciliation at the same time | Only the first changes the still-Pending transaction. | P6 |
| Forged webhook | Rejected: HMAC signature check fails. | TDR-010 |
| Signed webhook with a reference we don't know | Stored and logged as an error; nothing changes; answered 200. | TDR-010 |
| The bank refuses our request as invalid (HTTP 4xx) | Failed at once with the reason "technical error"; any hold is released; the message is Abandoned; an error is logged. | TDR-009 |
| The connection to the database is lost | Before the commit, the whole work runs again. During the commit, it is never run again: an operation with money checks what was saved, and any other answers with an error and is safe to repeat. An error while cleaning up never hides the first one. | TDR-009 |
| Same request sent twice (same idempotency key) | The second is rejected by the unique index. | TDR-006 |
| Two debits on the same wallet at the same moment | Serialized by the account row lock; the second sees the reduced available balance. | TDR-006 |
| A bug tries to overspend | `CHECK (Balance − HeldAmount ≥ 0)` refuses it; the transaction rolls back. | TDR-005 |
| Correction larger than the customer's available balance | Not applied. One open discrepancy is recorded for a person. | TDR-011 |
| Someone calls the API without a login, or for another customer's wallet | Refused. | TDR-013 |

---

## 9. Consistency boundaries (what is atomic)

| Operation | Written together in ONE database transaction |
|---|---|
| Sign-up | User + Wallet + ledger account |
| Top-up request | Transaction (Pending) + OutboxMessage |
| Withdraw request | Transaction (Pending) + Hold + OutboxMessage |
| P2P | Transaction (Completed) + journal entry (both wallets) |
| ApplyBankResult | Transaction status + hold capture/release + journal entry (+ outbox message → Sent, when done by the worker) |
| CorrectToBankStatus | Transaction status + correcting journal entry + Correction record |

These span several modules, so they use the shared connection + transaction unit of work (TDR-012).

---

## 10. Future evolution (not now)

| Change | How the design allows it |
|---|---|
| Real bank instead of the simulator | New `IBankClient` implementation + webhook mapping in BankIntegration; the simulator project, its control API and its admin page go away. |
| Message broker | The OutboxDispatcher publishes to the broker instead of calling the bank; the outbox stays. |
| Several API instances | Claim outbox rows with `UPDLOCK, READPAST`, or move the workers to a separate Worker process (TDR-008). |
| Bill / merchant payments | A new use case in Transactions with its own ledger postings; out of scope now. |

---

## 11. Decision references

| Topic | Record |
|---|---|
| .NET backend | [TDR-001](../TDRs/TDR-001-dotnet-backend.md) |
| SQL Server | [TDR-002](../TDRs/TDR-002-sql-server.md) |
| Modular monolith | [TDR-003](../TDRs/TDR-003-modular-monolith.md) |
| Integer money | [TDR-004](../TDRs/TDR-004-money-as-integer-minor-units.md) |
| Double-entry ledger with holds | [TDR-005](../TDRs/TDR-005-double-entry-ledger.md) |
| Idempotency + concurrency | [TDR-006](../TDRs/TDR-006-idempotency-and-concurrency.md) |
| Outbox | [TDR-007](../TDRs/TDR-007-transactional-outbox.md) |
| Worker technology | [TDR-008](../TDRs/TDR-008-background-worker-technology.md) |
| Retry / fault tolerance | [TDR-009](../TDRs/TDR-009-retry-and-fault-tolerance.md) |
| Bank simulator + webhooks | [TDR-010](../TDRs/TDR-010-bank-simulator-and-webhooks.md) |
| Reconciliation | [TDR-011](../TDRs/TDR-011-reconciliation-job.md) |
| EF Core data access | [TDR-012](../TDRs/TDR-012-data-access-ef-core.md) |
| Authentication and authorization | [TDR-013](../TDRs/TDR-013-authentication-and-authorization.md) |
| Web app | [TDR-014](../TDRs/TDR-014-web-app.md) |
| Testing tools | [TDR-015](../TDRs/TDR-015-testing-tools.md) |
| Repository, CI/CD, hosting | [TDR-016](../TDRs/TDR-016-repository-ci-and-hosting.md) |
| Bank simulator inside the wallet app | [TDR-017](../TDRs/TDR-017-bank-simulator-inside-the-wallet-app.md) |
| API conventions | [TDR-018](../TDRs/TDR-018-api-conventions.md) |
| Web app hosting and tools | [TDR-019](../TDRs/TDR-019-web-app-hosting-and-tools.md) |
| Open questions | [docs/README.md](../README.md#open-questions) |
