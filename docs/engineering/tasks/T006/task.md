# T006: Staff login and branches

- **Status:** Done
- **Open questions:** 0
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
2. `POST /api/staff/login` accepts only branches and admins. `POST /api/login` accepts only customers. The rules for the lock, the session and the logout are those of T005. A disabled branch gets 401 `branch_disabled` after the right password.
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

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). Building it added the new error codes to [TDR-018](../../../TDRs/TDR-018-api-conventions.md), and the logout of a branch to [TDR-013](../../../TDRs/TDR-013-authentication-and-authorization.md).

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| One login page or two? | A separate staff login page | 2026-12-31 |
| What does a branch code look like? | 3 to 20 letters, digits or hyphens, with at least one letter | 2026-12-31 |
| Where does the admin's user name come from? | Configuration, like the password | 2026-12-31 |
| What does a logout on one of a branch's computers do? | The same as for customers (T005): all the computers of that branch must log in again | 2027-01-01 |
| What is a disabled branch told when it logs in? | After the right password: 401 `branch_disabled`, so the page can say to contact the admin. After a wrong one: `wrong_credentials` | 2027-01-01 |

## Open questions

None.

## Verification

Run on 2027-01-01, on the developer's machine (Windows, SQL Server Express). The build, the full test run and the
`READ_COMMITTED_SNAPSHOT` run are from after the fixes of the review.

| Command or check | Result |
|---|---|
| All tests before any change | 280 passed, 0 failed, 0 skipped |
| The new integration tests before the code was written | 32 failed, as they should. The other 7 of those classes test what already worked |
| `dotnet build EWallet.slnx -c Release` | Succeeded, 0 warnings |
| `dotnet test --solution EWallet.slnx -c Release --no-build` | 336 passed, 0 failed, 0 skipped |
| The staff, admin, protection, login and sign-up tests with `READ_COMMITTED_SNAPSHOT` on, as on Azure | 94 passed, 0 failed |
| A database made by the version that is live now, with a customer, then opened by the new version | Without the admin settings it doesn't start, and names `Admin:UserName`. With them it starts, and the customer can still log in |
| The staff flows on that running app with `curl` | Admin login, add a branch, used code 409, wrong code and password 400, branch login, lookup 200 and 404, 403 for a wrong role, disable, then 401 for the open session and `branch_disabled` for the login |
| That app restarted without the admin settings | It starts, and the sessions from before still work |
| The logs of those runs | No password and no national ID number is in them |
| Six protections broken on purpose in temporary copies | Their tests failed, as they should: each login only for its own roles, sessions of a disabled branch, the login of a disabled branch, the admin's name as a phone number, the role of the branch addresses, the role of the lookup |
| Test databases left after the runs | 0 |

| Criterion | Test | State |
|---|---|---|
| T006-AC-01 | `FirstAdminTests.Creates_one_admin` | Passed |
| T006-AC-02 | `FirstAdminTests.Missing_setting_stops_startup` | Passed |
| T006-AC-03 | `StaffTests.Adds_a_branch` | Passed |
| T006-AC-04 | `AddBranchRequestTests`, `StaffTests.Refuses_a_wrong_field`, `Refuses_a_used_code`, `One_branch_at_the_same_moment` | Passed |
| T006-AC-05 | `StaffTests.Disables_a_branch` | Passed |
| T006-AC-06 | `StaffTests.Customer_is_refused_on_the_staff_login`, `Staff_is_refused_on_the_customer_login` | Passed |
| T006-AC-07 | `ApiProtectionTests.Each_role_reaches_only_its_own_endpoints` | Passed |
| T006-AC-08 | `StaffTests.Looks_up_a_customer` | Passed |
| T006-AC-09 | `StaffTests.National_id_is_only_for_branches`, `ApiProtectionTests.Each_role_reaches_only_its_own_endpoints` | Passed |
| T006-AC-10 | `ApiProtectionTests.Each_role_reaches_only_its_own_endpoints` | Passed |

Also tested: a branch and its login are saved together or not at all (`Failed_branch_leaves_nothing_behind`); the database refuses
a branch without a login (`Database_refuses_a_branch_without_a_user`); only branches can be disabled (`Disables_only_branches`); a
name that no account can have is answered like an unknown one (`Refuses_an_impossible_name`); the lock and the logout also apply to a branch (`Staff_follows_the_rules_of_customers`).

**Follows from the agreed rules, without a decision of its own:**

- Capital and small letters count as the same in a branch code and in the admin's user name, as ASP.NET Core Identity does.
- The app also doesn't start if the first admin's password breaks the rule of AU-10, or the user name is a phone number or has
  characters that ASP.NET Core Identity refuses, such as a space.
- A customer who tries the staff login gets the same answer as an unknown user, and it doesn't count as a wrong password.

**The answers, for the web pages (T009, T017, T018):**

- `POST /api/staff/login` takes `userName` and `password`: 204, 400 `invalid_input`, or 401 `wrong_credentials`, `account_locked` or
  `branch_disabled`.
- `GET /api/branches` answers a list of `code` and `isDisabled`, sorted by code. `POST /api/branches` takes `code` and `password`: 200
  with the branch, 400 `invalid_input`, or 409 `branch_code_used`. `POST /api/branches/{code}/disable`: 204, or 404 `not_found`.
- `POST /api/branch/customer-lookup` takes `phoneNumber`: 200 with `nationalId`, 400 `invalid_input`, or 404 `wallet_not_found`.

**For T013:** the ID of a branch is the ID of its login, so it is already in the session.

**To do by the owner before the merge:** in Azure, App Service → Settings → Environment variables, add `Admin__UserName` and
`Admin__Password` (two underscores), then Apply. Without them the new version doesn't start.

## Review

**Round 1, 2027-01-01:** all changed and new files, against the TDRs and the review checklist. A Release build gave 0
warnings, and all 333 tests passed. Unusual names were also sent, and logins at the same moment as a disable.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Must fix | `Identity/Sessions.cs:21`, `Identity/Branches.cs:51` | A user name with the character U+FFFE answers 500 instead of 401 on the staff login, which is open to everyone, and 500 instead of 404 when disabling a branch. ASP.NET Core Identity's `NormalizeName` fails on it. Nothing is saved, but anyone can fill the log with errors of ours. | TDR-018 | No user name has characters outside ASCII, so treat such a name as an unknown one before normalizing it, in the one place that loads the user | Fixed |
| 2 | Optional | `tests/Integration.Tests/LoginTests.cs`, `Accounts.cs` | Both have their own code to sign up, log in and check who is logged in. A change of the API must be made twice. | Maintainability | Let `LoginTests` use `Accounts` | Fixed |

Checked, with nothing to report: module references, `internal` types and schemas; the branch and its login in one unit of work;
the row lock; each address only for its own role; the national ID number and the passwords in logs, answers and errors; SQL with
parameters; the migration; no package known to be vulnerable. Tried and fine: 100 logins at the same moment as a disable (no
session survived), a name of 1,000,000 characters, broken characters, an empty body. A space after a name is ignored, because SQL
Server compares text that way; the password is still needed. The parts about money, the bank and Next.js don't apply to this task.

**Round 2, 2027-01-01, after the fixes:** the owner chose to fix both. 0 warnings, all 336 tests passed. The new test failed with a
500 before the fix and passes now. What the login tests of T005 check is the same. All of the code was reviewed again, and the
unusual names, the logins during a disable and the `READ_COMMITTED_SNAPSHOT` run were repeated. **No new findings.** The line
numbers above are from before the fixes.
