# T004: Customer sign-up

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T002](../T002/task.md)
- **Docs:** [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [TDR-013](../../../TDRs/TDR-013-authentication-and-authorization.md), [TDR-018](../../../TDRs/TDR-018-api-conventions.md), [TDR-012](../../../TDRs/TDR-012-data-access-ef-core.md), [architecture](../../../engineering/architecture.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

A new customer can sign up with a phone number, a national ID number and a password. In one step this creates the account, a wallet with a balance of 0, and the wallet's ledger account.

**Not in this task:** login (T005), branches and the admin (T006), the web page (T009), and any SMS check (PRD-007 AU-05).

## Why

Every operation needs a wallet on a phone number (BR-15), and withdrawals need the national ID number (PRD-003).

## How

1. **Identity:** ASP.NET Core Identity with its tables in the `identity` schema (TDR-013). The user name is the phone number in its standard form. The national ID number is saved with a unique index and never written to logs.
2. **Wallets:** a `Wallets` table (phone number, ledger account ID), with a contract to create a wallet and to find one by phone number.
3. `POST /api/customers`: checks the input (PRD-007 AU-08 to AU-10), then creates the user with the role `Customer`, the wallet and the ledger account in one unit of work. It doesn't log the customer in.
4. The error format of TDR-018 (ProblemDetails with a `code`), because this is the first endpoint with errors.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T004-AC-01 | A valid sign-up creates one account with the role Customer, one wallet and one ledger account with a balance of 0. | AC-AU-01 | Integration |
| T004-AC-02 | A sign-up with a phone number already used is rejected with 409, and no second wallet is created. | AC-AU-02 | Integration |
| T004-AC-03 | `01012345678`, `+201012345678` and `00201012345678` count as the same number. | AC-AU-10 | Unit, Integration |
| T004-AC-04 | Phone numbers with 10 or 12 digits, with letters, or starting with 013 are rejected with 400. | AC-AU-10 | Unit |
| T004-AC-05 | A sign-up without a national ID number is rejected with 400, and one with a national ID already used with 409. | AC-AU-07 | Integration |
| T004-AC-06 | A national ID with 13 or 15 digits, or with a letter, is rejected. One with 14 digits is accepted. | AC-AU-11 | Unit |
| T004-AC-07 | A password with 7 characters is rejected. One with 8 lowercase letters is accepted. | AC-AU-11 | Integration |
| T004-AC-08 | If creating the wallet fails, no account is left behind. | architecture §9 | Integration |
| T004-AC-09 | Two sign-ups with the same phone number at the same moment create one account. | AC-AU-02 | Integration |
| T004-AC-10 | The answer and the logs contain neither the password nor the national ID number. The database has only a hash of the password. | TDR-013 | Integration |
| T004-AC-11 | Every error is a ProblemDetails answer with a `code`. | TDR-018 | Integration |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| Which phone number, national ID and password rules? | Egyptian mobile saved as 01XXXXXXXXX; exactly 14 digits; at least 8 characters | 2026-12-31 |
| Is the customer logged in after sign-up? | No, the login page opens | 2026-12-31 |
| What do API errors look like? | ProblemDetails with a fixed code (TDR-018) | 2026-12-31 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
