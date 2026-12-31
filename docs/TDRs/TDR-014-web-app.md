# TDR-014: One Web App for Customers, Branches and Admins

- **Status:** Accepted
- **Date:** 2026-12-27
- **Related:** [PRD-007](../PRDs/PRD-007-accounts-and-web-app.md), [TDR-013](TDR-013-authentication-and-authorization.md)

## Context

The e-wallet needs a user interface. The owner wants a normal web app: **one app**, with the customer, the branch
and the admin in it.

## Decision

| Detail | Decision | Tag |
|---|---|---|
| Number of apps | One web app, with a customer area, a branch area and an admin area. | Agreed |
| Technology | **Next.js (App Router), React, TypeScript (strict), Tailwind CSS**. The owner didn't name one for this project; this comes from the owner's coding conventions. | Agreed |
| Business rules | None in the web app. It shows data and calls the API; the API checks everything again (role, limits, balance). Hiding a button is not security. | Agreed |
| Money | The API sends and receives whole minor units. The web app only formats them for display ([TDR-004](TDR-004-money-as-integer-minor-units.md)). | Agreed |
| Status of a Pending operation | The open page asks the API for the status every **3 seconds**, until it is Completed or Failed. | Agreed |
| Idempotency key | The page creates the key when the customer or employee opens the form, so a double click sends the same key twice and only one is accepted. | Agreed |
| Branch area | Top-up, withdraw with the ID check, and the live status of the operation. | Agreed |
| Admin area | Branches, corrections, discrepancies, all transactions (view only), and the simulator's controls. | Agreed |
| Language | English only. | Agreed |
| Hosting and tools | Vercel, npm and Node.js LTS: [TDR-019](TDR-019-web-app-hosting-and-tools.md). | Agreed |

## Consequences

- One more thing to run: the web app, next to the API and the bank simulator.
- The branch and admin areas are in the same app, so the API's role checks are what really protects them.

## Alternatives considered

| Option | Why not |
|---|---|
| A separate app for each role | The owner chose one app. |
| Live updates from the server (SignalR / WebSockets) | Asking every few seconds is simpler, and enough for an operation that takes seconds or minutes. |
| Blazor (.NET) | Would keep everything in .NET, but the owner's conventions use Next.js. |
