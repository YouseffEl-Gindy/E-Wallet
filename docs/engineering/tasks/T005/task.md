# T005: Customer login and session

- **Status:** Planned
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

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| How long is the lock, and how long is a session? | 15 minutes after 5 wrong passwords; 8 hours without use | 2026-12-31 |
| How is request forgery stopped? | ASP.NET Core's built-in antiforgery token (TDR-018) | 2026-12-31 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
