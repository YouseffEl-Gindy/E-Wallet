# TDR-017: The Bank Simulator Runs Inside the Wallet App

- **Status:** Accepted
- **Date:** 2026-12-31 (revised 2027-01-02)
- **Related:** [PRD-005](../PRDs/PRD-005-bank-simulator.md), [TDR-002](TDR-002-sql-server.md), [TDR-003](TDR-003-modular-monolith.md), [TDR-010](TDR-010-bank-simulator-and-webhooks.md), [TDR-016](TDR-016-repository-ci-and-hosting.md)

## Context

[TDR-010](TDR-010-bank-simulator-and-webhooks.md) made the simulator a separate process with its own database, and allowed its control API only in development and test. The wallet now runs on Azure, and the owner wants to try top-up and withdraw there, without a second Azure app.

## Decision

This replaces three rows of TDR-010: **Form**, **Storage** and **Protecting the control API**. The rest of TDR-010 stays: scenarios, webhooks, signatures, duplicate detection, and the contract between the wallet and the bank.

| Detail | Decision | Tag |
|---|---|---|
| Form | Its own project, `src/BankSimulator`, in the same solution. It runs **inside the Wallet Host process**: one deployment, one Azure app. | Agreed |
| How the wallet calls it | **Real HTTP**, through `IBankClient`, at an address like `/bank-simulator` on the app's own host. The address comes from configuration, so a real bank can replace it. | Agreed |
| Protecting the bank's addresses | Create request and get status need a **secret key**, sent in a header and read from configuration: the header `X-Api-Key` and the setting `Bank:ApiKey`. A login never replaces the key. | Agreed |
| Webhooks | Real HTTP calls to the wallet's webhook address, signed as in TDR-010. | Agreed |
| Storage | The schema `bank_simulator` in the **wallet database**, with its own DbContext and migrations. | Agreed |
| Boundary | No wallet module may reference the simulator project or use its schema, and the simulator references no wallet module. A test checks the references. | Agreed (first half); Derived (second half: it stands for an external system) |
| Control API | Only a logged-in **Admin** can call it, from a page in the admin area. There is no Swagger page. It is allowed on the demo. | Agreed |
| When a real bank comes | The simulator project, its control API and its admin page are removed. | Derived (TDR-010) |

## Consequences

- Nothing new to create in Azure, and only one free database has to stay awake.
- Timeouts, retries and signatures are still exercised, because the calls are real HTTP.
- When the app sleeps or stops, the "bank" stops with it. A bank outage can only be tried with the scenario "Bank unavailable".
- The simulator uses part of the wallet app's daily processor limit ([TDR-016](TDR-016-repository-ci-and-hosting.md)).

## Alternatives considered

| Option | Why not |
|---|---|
| A second Azure app with its own database | One more app, database and deployment. The owner wants one app. |
| Simulator on the developer's machine only | On Azure, every top-up and withdrawal would end as Failed. |
| Direct calls in code, without HTTP | Timeouts, retries and webhook signatures would never really be exercised. |
| Swagger page protected by a key | The owner chose a page in the admin area. |
