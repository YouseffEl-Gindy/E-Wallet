# TDR-013: Authentication and Authorization

- **Status:** Accepted
- **Date:** 2026-12-27 (revised 2027-01-02)
- **Related:** [PRD-007](../PRDs/PRD-007-accounts-and-web-app.md), [TDR-003](TDR-003-modular-monolith.md), [TDR-010](TDR-010-bank-simulator-and-webhooks.md)

## Context

Three kinds of callers use the e-wallet: customers, branches and admins. We need to know **who** is calling
(authentication) and **what they may do** (authorization).

## Decision

### Agreed
- Customers sign up and log in with their phone number: a normal sign-up and login, with authentication and authorization.
- Each **branch has its own API credential**, and the branch ID is saved on every transaction it makes.
  The database refuses a top-up or withdrawal without a branch, and a transfer with one.
- Customers, branches and admins use the same web app.
- National ID number is required at sign-up, and one national ID has one wallet.
- No SMS check of the phone number in the first version. **It must be added before real use.**

### Details (Agreed)

| Detail | Decision |
|---|---|
| Library | **ASP.NET Core Identity**, which is part of .NET. It handles users, password hashing and roles, so we don't write security code ourselves. Its tables are saved with Microsoft's package `Microsoft.AspNetCore.Identity.EntityFrameworkCore`. |
| User name | The phone number, saved in one standard form, so the same number written in two ways can't create two accounts. The national ID number also has a unique index. The accepted formats are in PRD-007 (AU-08, AU-09). |
| Login session | A **cookie**. Microsoft recommends cookies for browser apps, because the browser handles them without exposing them to JavaScript. It ends after 8 hours without use, and the browser forgets it when it is closed. A browser set to reopen its last tabs may keep it. |
| Request forgery | Because the browser sends cookies by itself, requests that change something need anti-forgery (CSRF) protection: ASP.NET Core's built-in token ([TDR-018](TDR-018-api-conventions.md)). |
| Logout | It ends **all the sessions of that account, on every device**, also for a branch whose computers share one login. Every request checks in the database that its session hasn't ended, because deleting the cookie alone doesn't stop a copy of it. |
| Password guessing | The account is locked for 15 minutes after 5 wrong passwords. Logins of one account wait for each other, so wrong passwords sent at the same moment are all counted. |
| Password rule | At least 8 characters, and not only spaces. There is no other rule. |
| Two logins | One for customers (phone number) and one for staff (branch code or admin user name). Each accepts only its own roles. |
| Roles | `Customer`, `Branch`, `Admin`. Every endpoint says which role it allows. |
| Own data only | Role checks are not enough: the wallet is always taken from the logged-in customer, never from an ID sent in the request. |
| Branch credential | One per branch, stored only as a hash, and it can be cancelled. It is a **branch login** for the branch area of the web app: a branch code and a password, created by an admin. |
| First admin | Created when the system is set up, with the user name and the password coming from configuration, never written in the code. Nobody can sign up as an admin. |
| Bank webhook | Not a user. It is protected by its signature ([TDR-010](TDR-010-bank-simulator-and-webhooks.md)). |
| National ID number | Personal data: returned only to those allowed in PRD-007 §3, and never written to logs. |

## Consequences

- A new **Identity** module with its own database schema ([TDR-003](TDR-003-modular-monolith.md)).
- Sign-up creates the user, the wallet and its ledger account in one database transaction.
- **Known risk until the SMS check is added:** someone can sign up with a phone number that isn't theirs.
- One login per branch means we know which **branch** made an operation, but not which employee.

## Alternatives considered

| Option | Why not |
|---|---|
| Tokens (JWT) kept in the browser | The app must then keep the token safe itself. Useful later if there is a mobile app. |
| External login service | Outside .NET, and more than we need now. |
| Our own login code | Easy to get wrong; ASP.NET Core Identity already does it. |
