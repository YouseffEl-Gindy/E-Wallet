# T006: Staff login and branches

- **Status:** Planned
- **Open questions:** 1
- **Date:** 2026-12-31
- **Depends on:** [T005](../T005/task.md)
- **Docs:** [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [PRD-003](../../../PRDs/PRD-003-withdraw.md), [TDR-013](../../../TDRs/TDR-013-authentication-and-authorization.md), [TDR-018](../../../TDRs/TDR-018-api-conventions.md), [TDR-016](../../../TDRs/TDR-016-repository-ci-and-hosting.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

The first admin exists as soon as the system is set up. The admin can add branches, see them and disable them. Branches and the admin log in through their own staff login. A branch can look up the national ID number saved for a phone number, to compare it with the card.

**Not in this task:** the pages (T009 for the login page, T017 for branches, T018 for the ID check), changing a branch's password, and enabling a disabled branch again: PRD-007 only says add and disable.

## Why

Only a branch can do top-ups and withdrawals (PRD-002, PRD-003), and only an admin can add branches (PRD-007 §3).

## How

1. When the app starts and there is no admin yet, it creates one from the settings `Admin:UserName` and `Admin:Password`. If they are missing at that moment, the app doesn't start and names the missing setting.
2. `POST /api/staff/login` accepts only branches and admins. `POST /api/login` accepts only customers. The rules for the lock and the session are those of T005.
3. A `Branches` table, and for admins only: `GET /api/branches`, `POST /api/branches` (code and password), `POST /api/branches/{code}/disable`.
4. `POST /api/branch/customer-lookup` for branches: takes a phone number and returns the national ID number. The phone number is sent in the body, so it doesn't end up in web server logs.
5. Before the merge, the **owner** adds the two admin settings in Azure, with step-by-step help. README lists their names, never their values.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T006-AC-01 | On an empty database, the app creates one admin from the settings. A second start creates no other and doesn't change the password. | TDR-013 | Integration |
| T006-AC-02 | Without the admin settings on an empty database, the app doesn't start, and the error names the setting. | TDR-013 | Integration |
| T006-AC-03 | An admin adds a branch, and that branch can log in on the staff login. | PRD-007 §3 | Integration |
| T006-AC-04 | Branch codes with 2 or 21 characters, without a letter, or with a space are rejected with 400. A code already used is rejected with 409. | AC-AU-14 | Unit, Integration |
| T006-AC-05 | A disabled branch can't log in, and a session that was already open stops working on its next request. | AC-AU-08 | Integration |
| T006-AC-06 | A branch or an admin can't log in on the customer login, and a customer can't log in on the staff login. | AC-AU-13 | Integration |
| T006-AC-07 | Customers and branches get 403 on every branch management address. | PRD-007 §3 | Integration |
| T006-AC-08 | A branch gets the national ID number for a phone number with a wallet, and 404 for one without. | AU-06, AU-07 | Integration |
| T006-AC-09 | A customer and an admin get 403 on the lookup, and the national ID number is not in the logs. | AU-07 | Integration |
| T006-AC-10 | There is no address through which an admin can change a balance. | AC-AU-09 | Integration |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| One login page or two? | A separate staff login page | 2026-12-31 |
| What does a branch code look like? | 3 to 20 letters, digits or hyphens, with at least one letter | 2026-12-31 |
| Where does the admin's user name come from? | Configuration, like the password | 2026-12-31 |

## Open questions

| # | Question | Option A | Option B |
|---|---|---|---|
| 1 | A logout ends all the sessions of an account, on every device (decided in T005 for customers). A branch has one login, which several computers may share. What does a logout on one of them do? | The same: every computer of the branch must log in again. Nothing to build, and the safest | Only that computer is logged out. Needs a saved list of sessions |

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
