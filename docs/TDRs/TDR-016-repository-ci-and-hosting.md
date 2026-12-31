# TDR-016: Repository, CI/CD and Hosting

- **Status:** Accepted
- **Date:** 2026-12-27
- **Related:** [TDR-001](TDR-001-dotnet-backend.md), [TDR-002](TDR-002-sql-server.md), [TDR-008](TDR-008-background-worker-technology.md), [TDR-011](TDR-011-reconciliation-job.md), [TDR-012](TDR-012-data-access-ef-core.md)

## Context

The code needs a home, an automatic check of every change, and a place to run. The owner wants deployment from the first task, at no cost.

## Decision

### Repository (Agreed)

| Detail | Decision |
|---|---|
| Place | **Public** GitHub repository `YouseffEl-Gindy/E-Wallet`, main branch `main`. |
| First commit | One direct push to `main` with only the docs and the skills. After that `main` is protected, and every change goes through a pull request. |
| Protection of `main` | GitHub blocks a merge until CI passes. No approval from a second person is required, because the owner works alone and GitHub doesn't let people approve their own pull request. |
| Commit email | The owner's GitHub private (noreply) address, set for this repository only. |

### CI and CD (Agreed)

| Detail | Decision |
|---|---|
| Tool | **GitHub Actions**. |
| CI | On every pull request: build, then run all the tests, with a SQL Server container ([TDR-015](TDR-015-testing-tools.md)). |
| CD | After every merge to `main`, once CI has passed there: stop the app, deploy the wallet, start the app, then check `/health`. Stopping it first means the old version can't answer the check. The demo is offline for a short time during each deployment. |
| Permission to deploy | **OpenID Connect**: Azure trusts only this repository's `main` branch and gives a short-lived key for each deployment. No Azure password is stored in GitHub. |

### Hosting (Agreed)

| Detail | Decision |
|---|---|
| App | **Azure App Service, Free plan (F1)**. |
| Database | **Azure SQL Database, free offer**, with its own database for the wallet. |
| Database login | **Managed identity**: Azure confirms who the app is. There is no database password. The identity may read, write and change tables, because migrations run at startup ([TDR-012](TDR-012-data-access-ef-core.md)). |
| Purpose | A **demo**, not for real customers or real personal data. |
| Domain | None for now. The app uses the HTTPS address that Azure gives it. |
| Bank simulator | Runs inside the wallet app ([TDR-017](TDR-017-bank-simulator-inside-the-wallet-app.md)). |
| Web app | Vercel, free plan ([TDR-019](TDR-019-web-app-hosting-and-tools.md)). |

## Known limits of the free plan

- **The app sleeps.** Azure unloads it after 20 minutes without requests. The outbox worker (TDR-008) and the reconciliation job (TDR-011) stop with it, and continue when someone opens the app. Pending operations wait until then, so the times promised in TDR-009 and TDR-011 don't hold while it sleeps.
- **The app has a daily limit** on processor time. If it is used up, Azure stops the app until the next day.
- **The database has a monthly limit** of 100,000 vCore-seconds. A worker that asks the database every few seconds keeps it awake, and that would use the limit in about 2 days of continuous running (100,000 ÷ 0.5 vCore ≈ 55 hours). Looked at again on 2026-12-31: the outbox worker now wakes up only when needed ([TDR-008](TDR-008-background-worker-technology.md)). The reconciliation job still uses the database every 5 minutes while the app is awake.
- The first request after a sleep is slow, because both the app and the database have to wake up.

## Consequences

- Hosting costs nothing.
- For real use, the plan must change to one that is always running. The code doesn't change, only the hosting.

## Alternatives considered

| Option | Why not |
|---|---|
| Azure paid (Basic plan, Always On) | Works exactly as designed, but costs money every month. |
| DigitalOcean Droplet | Always running, but no free plan can run this app: about $24 a month for a size that also fits SQL Server. |
| CI only, deploy later | The owner wants deployment from the first task. |
| Private repository | On GitHub's free plan, `main` can't be protected. |
| Publish profile for deployment | A long-lived password stored in GitHub. |
| Database user and password | One more secret to protect. |
