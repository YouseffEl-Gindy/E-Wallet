# TDR-019: Web App Hosting and Tools

- **Status:** Accepted
- **Date:** 2026-12-31
- **Related:** [TDR-013](TDR-013-authentication-and-authorization.md), [TDR-014](TDR-014-web-app.md), [TDR-015](TDR-015-testing-tools.md), [TDR-016](TDR-016-repository-ci-and-hosting.md)

## Context

[TDR-014](TDR-014-web-app.md) chose Next.js, but not where it runs. Login uses a cookie ([TDR-013](TDR-013-authentication-and-authorization.md)), so the browser must see the web app and the API at one address.

## Decision (Agreed)

| Detail | Decision |
|---|---|
| Hosting | **Vercel, free plan**, as part of the demo. |
| One address for the browser | The browser only talks to the web app's address. Next.js passes every `/api` call through to the wallet on Azure (a rewrite), so the login cookie belongs to the web app's address. |
| Publishing | Vercel is connected to the GitHub repository and publishes **only after a merge to `main`**. No previews for pull requests. No Vercel password is stored in GitHub. |
| Checks | GitHub Actions checks the web app on every pull request, and a merge is blocked until it passes. |
| Package manager | **npm**. |
| Node.js | The **LTS** version that is current when T009 starts, fixed in the repository, so every machine, CI and Vercel use the same one. |

## Consequences

- The full Next.js is available, and the web app stays awake when the wallet sleeps. The first call after a sleep is still slow.
- A second account and a second deployment to look after.
- A merge publishes the web app and the wallet separately, so for a few minutes one can be newer than the other. Acceptable for a demo.
- The bank's webhook and the simulator's bank addresses don't go through Vercel.

## Alternatives considered

| Option | Why not |
|---|---|
| Static files served by the wallet app | One deployment and one address, but no Next.js server features. The owner chose Vercel. |
| A preview for every pull request | The previews would use the demo's wallet and change its data. |
| pnpm | One more tool to install and set up in CI. |
