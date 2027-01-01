# T005: Customer login and session

- **Status:** Done
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T004](../T004/task.md)
- **Docs:** [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [TDR-013](../../../TDRs/TDR-013-authentication-and-authorization.md), [TDR-018](../../../TDRs/TDR-018-api-conventions.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

A customer can log in with the phone number and password, stay logged in through a cookie, and log out. From now on every address of the API is closed to people who aren't logged in, except the ones on the list in AC-AU-04.

**Not in this task:** the staff login (T006), the balance (T008) and the web pages (T009).

## Why

Customers may only reach their own wallet (PRD-007 §3), so the API must know who is calling.

## How

1. `POST /api/login`, `POST /api/logout`, and `GET /api/me`, which says who is logged in and with which role.
2. The session is a cookie that ends after 8 hours without use (TDR-013).
3. Every endpoint needs a login by default. An open endpoint must say so itself.
4. `GET /api/antiforgery` hands out the token. Every request that changes something needs it, including sign-up and login (TDR-018). The bank's own addresses don't, because no browser calls them.
5. Five wrong passwords lock the account for 15 minutes.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T005-AC-01 | The right phone number and password log the customer in, in any of the three accepted phone formats, and `/api/me` shows the role Customer. | AU-01, AC-AU-10 | Integration |
| T005-AC-02 | A wrong password and an unknown phone number get the same answer, 401, and no session. | AC-AU-03 | Integration |
| T005-AC-03 | After 5 wrong passwords, the right one is refused too. After 15 minutes it works again. | AC-AU-12 | Integration |
| T005-AC-04 | A test goes through all endpoints of the app and fails if one is open without being on the list in AC-AU-04. | AC-AU-04 | Integration |
| T005-AC-05 | A request that changes something without a valid antiforgery token is refused with 400 and changes nothing. | TDR-018 | Integration |
| T005-AC-06 | After logout, `/api/me` answers 401. | AU-01 | Integration |
| T005-AC-07 | A session not used for 8 hours has ended. One used after 7 hours still works. | AU-10 | Integration |
| T005-AC-08 | JavaScript can't read the session cookie. | TDR-013 | Integration |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). Building it added the new error codes to [TDR-018](../../../TDRs/TDR-018-api-conventions.md), and the decisions of 2027-01-01 to [TDR-013](../../../TDRs/TDR-013-authentication-and-authorization.md).

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| How long is the lock, and how long is a session? | 15 minutes after 5 wrong passwords; 8 hours without use | 2026-12-31 |
| How is request forgery stopped? | ASP.NET Core's built-in antiforgery token (TDR-018) | 2026-12-31 |
| What does a login on a locked account answer? | 401 like every failed login, with its own code `account_locked`, from the 5th wrong password on | 2027-01-01 |
| Is the customer still logged in after closing the browser? | No. The browser forgets the cookie, and the 8 hours still apply while it is open | 2027-01-01 |
| What does a logout end? (from the review) | All the sessions of that account, on every device. Every request checks it in the database | 2027-01-01 |

## Open questions

None.

## Verification

Run on 2027-01-01, on the developer's machine (Windows, SQL Server Express). The build, the full test run, the
`READ_COMMITTED_SNAPSHOT` run and the logout on two devices are from after the fixes of the review.

| Command or check | Result |
|---|---|
| All tests before any change | 243 passed, 0 failed, 0 skipped |
| The 27 new integration tests before the code was written | All failed, as they should |
| `dotnet build EWallet.slnx -c Release` | Succeeded, 0 warnings |
| `dotnet test --solution EWallet.slnx -c Release --no-build` | 280 passed, 0 failed, 0 skipped |
| The login, protection and sign-up tests with `READ_COMMITTED_SNAPSHOT` on, as on Azure | 59 passed, 0 failed |
| The Host started on a new, separate database, and called with `curl` | Sign-up 200, login 204, `/api/me` 200, logout 204, then `/api/me` 401. Wrong passwords 1 to 4 `wrong_credentials`, the 5th and then the right one `account_locked`. Without a token, not JSON, a number as the phone number, broken characters: 400 |
| The Host called from two devices and with a copied cookie | After a logout on the first device, all three get 401. A new login works |
| The log of these runs | Neither a password nor the national ID number is in it |
| Eleven protections broken on purpose, one at a time, in temporary copies | Their tests failed, as they should: the row lock (20 guesses went through instead of 4), the renewal at every use, logout opened to everyone, endpoints mapped outside the closed group, no token check, a cookie that JavaScript can read, a lock of 14 minutes, the token read from forms, redirects instead of 401, sessions checked only every 30 minutes, values of the database commands in the log |
| Test databases left after the runs | 0 |

| Criterion | Test | State |
|---|---|---|
| T005-AC-01 | `LoginTests.Logs_in` | Passed |
| T005-AC-02 | `LoginTests.Refuses_a_wrong_password` | Passed |
| T005-AC-03 | `LoginTests.Locks_after_5_wrong_passwords`, `Counts_wrong_passwords_at_the_same_moment` | Passed |
| T005-AC-04 | `ApiProtectionTests.Only_the_listed_endpoints_are_open` | Passed |
| T005-AC-05 | `ApiProtectionTests.Refuses_a_request_without_a_valid_token`, `Token_belongs_to_the_session`, `Token_is_not_cached` | Passed |
| T005-AC-06 | `LoginTests.Logs_out`, `Logout_ends_every_session`, `Logs_out_at_the_same_moment` | Passed |
| T005-AC-07 | `LoginTests.Ends_after_8_hours_without_use` | Passed |
| T005-AC-08 | `LoginTests.Session_cookie_is_protected` | Passed |

Also tested: a login with a wrong field (`LoginTests.Refuses_a_wrong_field`, `LoginRequestTests`), 4 wrong passwords don't lock
(`Right_password_starts_the_count_again`), the password and the national ID number
are never logged (`Secrets_are_never_logged`), and a broken form answers
400 (`Refuses_a_broken_form`).

**Changed in the tests of T004:** they now use a client that sends the antiforgery token, because sign-up needs it from now on.
What they check is the same.

**The answers, for the web page (T009):**

- `GET /api/antiforgery` answers `token`. Send it in the header `RequestVerificationToken` with every request that changes
  something. A token belongs to who is logged in: **get a new one after a login, a logout, or a session that ended**.
- `POST /api/login` takes `phoneNumber` and `password`. It answers 204, 400 `invalid_input`, or 401 `wrong_credentials` or
  `account_locked`.
- `GET /api/me` answers `userName` (for a customer, the phone number) and `role`, or 401 `unauthorized`. `POST /api/logout`
  answers 204.

**For T006:** every request compares the session's security stamp with the saved one. Changing the stamp of a user
(`UpdateSecurityStampAsync`) ends all their sessions at the next request, which a disabled branch needs too.

**Not tested here:** 403 for a wrong role, because no endpoint is for one role only yet (T006-AC-07).

**To check after the merge, on Azure:** the cookies have `Secure`, and a session still works after the app restarts.

## Review

**Round 1, 2027-01-01:** all changed and new files, against the TDRs and the review checklist. A Release build gave 0
warnings, and all 278 tests passed. Logout was also tried with an old cookie, and while a page keeps asking the server.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Must fix | `Identity/SessionEndpoints.cs:45`, `Identity/IdentityModule.cs:48` | Logout only deletes the cookie in the browser; the server doesn't end the session. **(a)** An answer that is still on its way during the logout renews the cookie, so the customer is logged in again: 53 of 60 logouts while a page asked without a pause. T010's page asks every 3 seconds, so there it is rarer, but possible. **(b)** A copy of the cookie still works after the logout, and for ever if it is used every 8 hours (tried for 21 hours). | T005-AC-06, TDR-013 | End the session on the server too. The owner decided: a logout ends all the sessions of the account | Fixed |
| 2 | Should fix | `docs/TDRs/TDR-018` | The header `RequestVerificationToken`, and the rule that a token belongs to who is logged in (so a new one is needed after a login or logout), are only in the code and in this file. T009 must follow them and links TDR-018, not this task. | Docs match the code | Add both to TDR-018 | Fixed |
| 3 | Optional | `tests/Integration.Tests/LoginTests.cs` (`Password_is_never_logged`) | A login saves the whole user again, with the national ID number, but the test looks only for the password in the log. The number isn't there today; nothing would notice if that changed. | TDR-013 | Look for the national ID number too | Fixed |

Checked, with nothing to report: module references, `internal` types and schemas; the row lock and what is saved together;
SQL with parameters; the error codes; every endpoint closed unless it is on the list; the antiforgery check; no package known
to be vulnerable; a password of 1,000,000 characters (0.1 seconds). That a phone number has an account can be found out through
the lock, but sign-up already says so. The parts about money, the bank and Next.js don't apply to this task.

**Round 2, 2027-01-01, after the fixes:** the owner chose to fix all three. 0 warnings, all 280 tests passed. The new test of the
logout failed before the fix and passes now, and 0 of 60 logouts were undone while a page kept asking. The fix first answered 500 on the second
device, because not all of the cookies of ASP.NET Core Identity were registered; the same test found it. All of the code was
reviewed again. **No new findings.** The line numbers above are from before the fixes.
