# TDR-019: Web App Hosting and Tools

- **Status:** Accepted
- **Date:** 2026-12-31 (revised 2027-01-01)
- **Related:** [TDR-013](TDR-013-authentication-and-authorization.md), [TDR-014](TDR-014-web-app.md), [TDR-015](TDR-015-testing-tools.md), [TDR-016](TDR-016-repository-ci-and-hosting.md)

## Context

[TDR-014](TDR-014-web-app.md) chose Next.js, but not where it runs. Login uses a cookie ([TDR-013](TDR-013-authentication-and-authorization.md)), so the browser must see the web app and the API at one address.

## Decision (Agreed)

| Detail | Decision |
|---|---|
| Hosting | **Vercel, free plan**, as part of the demo. |
| One address for the browser | The browser only talks to the web app's address. Next.js passes every `/api` call through to the wallet on Azure (a rewrite), so the login cookie belongs to the web app's address. |
| Publishing | Vercel is connected to the GitHub repository and publishes **only after a merge to `main`**. No previews for pull requests: [vercel.json](../../src/WebApp/vercel.json) turns them off for every branch except `main`. No Vercel password is stored in GitHub. |
| Checks | GitHub Actions checks the web app on every pull request, and a merge is blocked until it passes. The checks are steps of the job "Build and test", because that is the one job GitHub waits for: lint, tests, and a build, which also checks the types. |
| Lint | **ESLint** with Next.js's own rules. They don't support TypeScript 7 yet, so TypeScript stays at 6.0 until they do. |
| Package manager | **npm**. |
| Node.js | **24**, fixed in `package.json`, so every machine, CI and Vercel use the same one. It is an LTS version and supported until April 2028. 26 became the newest LTS in October 2026, but the owner's machine has 24, and the owner chose to stay on it. |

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
| Node.js 26 | Supported a year longer, but it would replace 24 for every project on the owner's machine. |
| pnpm | One more tool to install and set up in CI. |
