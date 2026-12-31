# T009: Web app setup, sign-up and login pages

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T006](../T006/task.md)
- **Docs:** [TDR-014](../../../TDRs/TDR-014-web-app.md), [TDR-019](../../../TDRs/TDR-019-web-app-hosting-and-tools.md), [TDR-015](../../../TDRs/TDR-015-testing-tools.md), [TDR-016](../../../TDRs/TDR-016-repository-ci-and-hosting.md), [TDR-018](../../../TDRs/TDR-018-api-conventions.md), [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

The web app exists and is online on Vercel. A customer can sign up and log in, and staff can log in on their own page. Each role lands in its own area, which is still empty.

**Not in this task:** the content of the customer area (T010), the branch area (T018) and the admin area (T017, T019, T022).

## Why

All three roles work in one web app (WA-01), and the three operations are tried by hand through it.

## How

1. `src/WebApp`: Next.js (App Router), React, TypeScript strict, Tailwind CSS, npm, and the current Node.js LTS version fixed in the repository (TDR-019).
2. Every `/api` call is passed through to the wallet. The wallet's address comes from an environment variable: the local app during development, Azure on Vercel.
3. One API client that adds the antiforgery token and turns errors into messages by their `code`. One function that formats minor units, and one that reads an amount the user typed, without floating-point numbers (TDR-004).
4. Pages: `/sign-up`, `/login`, `/staff/login`, and logout. After login each role goes to its own area. Someone without the right role is sent away from the others.
5. Vitest and React Testing Library. CI also type-checks, tests and builds the web app, and a failure blocks the merge.
6. The **owner** creates the Vercel project, with step-by-step help, connects it to the repository, and turns off previews for pull requests.
7. README: how to run the web app and its tests.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T009-AC-01 | The sign-up page shows a message for each invalid field, and for a phone number or national ID already used. | AC-AU-02, AC-AU-07 | UI |
| T009-AC-02 | After a sign-up, the login page opens and says that the account is ready. | AU-11 | UI |
| T009-AC-03 | A wrong password shows an error and stays on the page. A locked account says to try again later. | AC-AU-03, AC-AU-12 | UI |
| T009-AC-04 | After login, a customer, a branch and an admin each land in their own area. | WA-02 | UI |
| T009-AC-05 | A customer who opens the address of the branch or admin area doesn't see it. | AC-AU-06 | UI |
| T009-AC-06 | 10005 is shown as "100.05 EGP". "100.05" typed by the user becomes 10005, and "1.005" or "abc" is refused. | AC-GEN-01 | UI |
| T009-AC-07 | A pull request with a failing web test can't be merged. | TDR-019 | Check on GitHub |
| T009-AC-08 | On the Vercel address, sign-up, login and logout work against the wallet on Azure, and the browser calls no other address. | TDR-019 | Check after merge |
| T009-AC-09 | A pull request creates no Vercel preview. | TDR-019 | Check on Vercel |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| Where does the web app run? | Vercel free plan, published only after a merge to main | 2026-12-31 |
| Which language? | English only | 2026-12-31 |
| Which test tools? | Vitest and React Testing Library | 2026-12-31 |
| Which package manager and Node.js version? | npm and the current LTS | 2026-12-31 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
