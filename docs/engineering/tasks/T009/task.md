# T009: Web app setup, sign-up and login pages

- **Status:** Done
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

1. `src/WebApp`: Next.js (App Router), React, TypeScript strict, Tailwind CSS, npm, ESLint, and Node.js 24 fixed in the repository (TDR-019).
2. Every `/api` call is passed through to the wallet. The wallet's address comes from an environment variable: the local app during development, Azure on Vercel.
3. One API client that adds the antiforgery token and turns errors into messages by their `code`. One function that formats minor units, and one that reads an amount the user typed, without floating-point numbers (TDR-004).
4. Pages: `/sign-up`, `/login`, `/staff/login`, and logout. After login each role goes to its own area. Someone without the right role is sent away from the others.
5. Vitest and React Testing Library. CI also lints, type-checks, tests and builds the web app, and a failure blocks the merge.
6. The **owner** creates the Vercel project, with step-by-step help, and connects it to the repository, right after the merge. A file in the repository turns off the previews for pull requests.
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

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). Building it changed [TDR-019](../../../TDRs/TDR-019-web-app-hosting-and-tools.md) (Node.js 24, ESLint, how previews are turned off) and the [plan](../README.md) (when the Vercel project is made).

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| Where does the web app run? | Vercel free plan, published only after a merge to main | 2026-12-31 |
| Which language? | English only | 2026-12-31 |
| Which test tools? | Vitest and React Testing Library | 2026-12-31 |
| Which package manager and Node.js version? | npm and the current LTS | 2026-12-31 |
| The current LTS is now Node.js 26, and the owner's machine has 24. Which one? | Stay on 24. It is supported until April 2028 | 2027-01-01 |
| Which packages? | Next.js, React, Tailwind CSS, TypeScript, Vitest, jsdom and Testing Library, and also ESLint with Next.js's rules. TypeScript stays at 6.0, because those rules don't support 7 yet | 2027-01-01 |
| When is the Vercel project made? | Right after the merge, because Vercel publishes `main` at once, and the web app isn't there before | 2027-01-01 |
| Which typed amounts are accepted? | Digits with at most 2 decimals, also with spaces around them. A comma is refused, because it can mean thousands or decimals | 2027-01-01 |

## Open questions

None.

## Verification

Run on 2027-01-01, on the developer's machine (Windows, Node.js 24.18, SQL Server Express).

| Command or check | Result |
|---|---|
| All .NET tests before any change | 416 passed, 0 failed, 0 skipped |
| The web tests before the code was written | All 7 files failed, as they should |
| `npm run lint` | No errors, no warnings |
| `npm test` | 74 passed, 0 failed, 0 skipped |
| `npm run build` (also checks the types) | Succeeded, no warnings |
| `dotnet build EWallet.slnx -c Release` and all its tests | 0 warnings. 416 passed, 0 failed, 0 skipped |
| `npm audit` | 0 known vulnerabilities |
| A clean copy with only the files of the repository: `npm ci`, then the same steps as in CI, and the README's steps | All succeeded |
| The built web app and the real wallet on a separate database, in a browser | An empty form, a sign-up with `+20`, a wrong password, the login, the addresses of the other areas, the logout and a branch's login all did what the plan says. After the logout, `/api/me` answers 401. The browser called only the web app's address |
| The same without the wallet | "The wallet can't be reached", with a way to try again |
| Four protections broken on purpose in the clean copy | The tests failed, as they should: the role of the area, a new token for every change, the rule for amounts, the button that is off while sending |
| Test databases left after the runs | 0 |

| Criterion | Test (in `src/WebApp/src`) | State |
|---|---|---|
| T009-AC-01 | `app/sign-up/page.test.tsx` | Passed |
| T009-AC-02 | `app/sign-up/page.test.tsx`, `app/login/page.test.tsx` | Passed |
| T009-AC-03 | `app/login/page.test.tsx`, `app/staff/login/page.test.tsx` | Passed |
| T009-AC-04 | `app/login/page.test.tsx`, `app/staff/login/page.test.tsx`, `components/Area.test.tsx` | Passed |
| T009-AC-05 | `components/Area.test.tsx` | Passed |
| T009-AC-06 | `lib/money.test.ts` | Passed |
| T009-AC-07 | The web steps in the job "Build and test" of `ci-cd.yml`, which `main` requires | Passed: in pull request 12 (2027-01-01) a web test that failed on purpose made "Build and test" fail, and GitHub blocked the merge |
| T009-AC-08 | Checked on <https://e-wallet-egypt.vercel.app> | Passed: on 2027-01-02 the owner signed up, logged in and logged out there. The browser called only that address, and after the logout `/api/me` answers 401 |
| T009-AC-09 | `vercel.json` turns the previews off | **Not checked yet:** with the first pull request after the Vercel project exists |

Every test has its criterion's ID in its name. Also tested: the web app's own address leads to the right place; a logout, also when the
session had already ended or when it fails; an error page of the host; a code that the web app doesn't know; a double click.

**Only Vercel can prove AC-09:** no preview for a pull request. It is checked with the pull request of T010.

**For the next pages (T010, T017 to T019, T022, T024):**

- `lib/api.ts`: `get` and `post`. A new error code gets its text in `messages` there, and its field in `fieldOfCode`.
- `components/ApiForm.tsx`: a form whose fields have the names of the API. It shows the API's messages at the fields, and
  says when it waits for the wallet.
- `lib/money.ts`: `formatAmount`, and `readAmount`, which returns null for an amount that isn't accepted.
- The `layout.tsx` of an area already checks the role. Only the content is missing.
- Tests use `testing/fakeApi.ts`, which refuses a change without a new token, like the real wallet.

## Review

**Round 1, 2027-01-01:** all changed and new files, against the TDRs and the review checklist. The lint check, the build of the
web app and the .NET Release build gave 0 warnings. All 74 web tests and all 416 .NET tests passed.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Must fix | `app/branch/layout.tsx:8`, `app/admin/layout.tsx:8` | No test checks which role each address really lets in, only the shared component. With the role `Customer` written in both files, a customer could open `/branch` and `/admin`, and all 74 tests still passed. The code itself is right today. | T009-AC-05, checklist: a test that fails if the behavior breaks | Test the three layouts themselves: each shows its content to its own role, and sends the other two away | Fixed |
| 2 | Should fix | `components/ApiForm.tsx:60` | While a form is being sent, the button only gets paler. When the wallet on Azure sleeps, that can take up to a minute, and the page looks stuck. The areas do say that they are connecting, but the forms don't. | Checklist, Next.js: loading states are shown | Show "Connecting to the wallet. This can take up to a minute." under the button while it is being sent | Fixed |
| 3 | Optional | `app/layout.tsx:7` | Every build downloads the font from Google. Without that connection the build fails (tried). In CI this would also block a merge, and the wallet's deployment, for a reason that has nothing to do with the code. | TDR-019: the checks block every merge | Keep the font file, 34 KB, and its license in the repository | Fixed |

Checked, with nothing to report: the other criteria that can be checked now; no business rules in the pages; amounts without fractions; one
API client; a new antiforgery token for every change; messages by code; no `any` and no ignored type errors; no secret in the code;
labels, keyboard and focus; the CI steps and their fixed versions; no known vulnerability in the packages. AC-07 to AC-09 still need
GitHub and Vercel, as Verification says. No .NET code changed.

**Round 2, 2027-01-01, after the fixes:** the owner chose to fix all three. All 85 web tests and all 416 .NET tests passed, and the
lint check and both builds gave 0 warnings. With the wrong roles written in again, 4 of the new tests failed. The build also worked
without a connection to Google. With a slow wallet in a browser, the new message appeared and went away again. "Log out" got the same
message, because it waits for the same wallet. All of the code was reviewed again. **No new findings.** The line numbers above are from
before the fixes.
