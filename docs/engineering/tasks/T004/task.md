# T004: Customer sign-up

- **Status:** Done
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

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The review changed [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [TDR-013](../../../TDRs/TDR-013-authentication-and-authorization.md) and [TDR-018](../../../TDRs/TDR-018-api-conventions.md).

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| Which phone number, national ID and password rules? | Egyptian mobile saved as 01XXXXXXXXX; exactly 14 digits; at least 8 characters | 2026-12-31 |
| Is the customer logged in after sign-up? | No, the login page opens | 2026-12-31 |
| What do API errors look like? | ProblemDetails with a fixed code (TDR-018) | 2026-12-31 |
| Is a password of only spaces accepted? (from the review) | No, 400. Spaces inside a password are allowed | 2027-01-01 |
| May the package `Microsoft.AspNetCore.Identity.EntityFrameworkCore` be used? (from the review) | Yes, named in TDR-013 | 2027-01-01 |

## Open questions

None.

## Verification

Run on 2027-01-01, on the developer's machine (Windows, SQL Server Express). The build, the full test run and the
`READ_COMMITTED_SNAPSHOT` run are from after the fixes of the review.

| Command or check | Result |
|---|---|
| All tests before any change | 164 passed, 0 failed, 0 skipped |
| The new tests before the code was written | All failed, as they should |
| `dotnet build EWallet.slnx -c Release` | Succeeded, 0 warnings |
| `dotnet test --solution EWallet.slnx -c Release --no-build` | 243 passed, 0 failed, 0 skipped |
| The tests with sign-ups at the same moment, 5 more times | All passed every time |
| The sign-up tests with `READ_COMMITTED_SNAPSHOT` on, as on Azure | 31 passed, 0 failed |
| `dotnet ef migrations has-pending-model-changes` (Identity, Wallets) | No changes since the last migration |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages |
| The Host started on a database of T003 | Upgraded it; `/health` answered `Healthy` |
| Real sign-ups with `curl`: new, used phone number, used national ID, wrong fields, not JSON, unknown address | 200, 409, 409, 400, 400, 404, each error with its code. One user, one wallet and one ledger account were saved |
| The log of that run | Neither the password nor the national ID number is in it |
| The two migrations undone and applied again | Works in both directions |
| Five protections broken on purpose, in temporary copies | Their tests failed, as they should: EF Core logs the database's error (AC-10), no second check after a refused save (AC-09), the wallet in its own unit of work (AC-08), no default error answers (AC-11), digits of other scripts (AC-04) |
| Test databases left after the runs | 0 |

| Criterion | Test | State |
|---|---|---|
| T004-AC-01 | `SignUpTests.Creates_the_customer_and_the_wallet` | Passed |
| T004-AC-02 | `SignUpTests.Refuses_a_used_phone_number` | Passed |
| T004-AC-03 | `PhoneNumberTests.Accepted_forms`, `SignUpTests.Refuses_a_used_phone_number` | Passed |
| T004-AC-04 | `PhoneNumberTests.Refused_forms`, `SignUpRequestTests.Wrong_phone_number`, `SignUpTests.Refuses_a_wrong_field` | Passed |
| T004-AC-05 | `SignUpTests.Refuses_a_wrong_field`, `Refuses_a_used_national_id` | Passed |
| T004-AC-06 | `SignUpRequestTests.Wrong_national_id`, `Valid_request_has_no_errors` | Passed |
| T004-AC-07 | `SignUpRequestTests.Wrong_password`, `Accepted_password`, `SignUpTests.Refuses_a_wrong_field`, `Accepts_a_simple_password_of_8_characters` | Passed |
| T004-AC-08 | `SignUpTests.Failed_wallet_leaves_nothing_behind` | Passed |
| T004-AC-09 | `SignUpTests.One_account_at_the_same_moment` | Passed |
| T004-AC-10 | `SignUpTests.Secrets_are_never_shown` | Passed |
| T004-AC-11 | `SignUpTests.Every_error_has_a_code`, and every refusal in `SignUpTests` | Passed |

Also tested: a sign-up sets no cookie (`Does_not_log_in`); the database itself refuses a repeated phone number, national ID
or ledger account (`Database_refuses_repeated_values`); a wallet is refused outside a unit of work, and found by its phone
number (`WalletTests`).

**The answers, for the web page (T009):** 200 with `phoneNumber` in its standard form; 400 `invalid_input` with `errors` for
each field (`phoneNumber`, `nationalId`, `password`); 409 `phone_number_used` or `national_id_used`. An error that no module
names gets its HTTP name as the code, such as `not_found`, `bad_request` or `internal_server_error`.

**New package:** `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, the part of ASP.NET Core Identity (TDR-013) that saves
users in the database.

**Checked by hand only:** a request that isn't JSON answers 400 in development mode too. A test can't start the app in that
mode, because it would read the developer's own settings.

**Not covered here:** the antiforgery token for this address comes with T005.

## Review

**Round 1, 2027-01-01:** all changed and new files, against the TDRs and the review checklist. A Release build gave 0
warnings, and all 236 tests passed. Unusual sign-ups were also sent to the real app.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Must fix | `Identity/SignUpRequest.cs:32` | A password of 8 spaces answers 500. Our check accepts it, but ASP.NET Core Identity refuses a password of only spaces. Nothing is saved, but the customer isn't told what is wrong, and the log shows an error on our side. | AU-10, TDR-018 | The owner decided: refuse it with 400 | Fixed |
| 2 | Should fix | `Host/ApiErrors.cs:21`, `docs/TDRs/TDR-018` | The codes, and the rule that an unnamed error gets its HTTP name as the code, are only in the code and in this file. T005 to T016 add more codes, and T009 reads them. | Docs match the code | Add the form of a code and the codes so far to TDR-018, if the owner approves | Fixed |
| 3 | Should fix | `Directory.Packages.props:6`, `docs/TDRs/TDR-013` | The new package `Microsoft.AspNetCore.Identity.EntityFrameworkCore` isn't named in a TDR. TDR-013 says that the library is part of .NET, but this part of it is a separate package. | Checklist "Packages isolated" | Name it in TDR-013, if the owner approves the package | Fixed |
| 4 | Optional | `tests/Integration.Tests/WalletApp.cs:8` | The `logs` parameter takes any log provider, but only `RecordedLogs` gets every level. Another one would silently miss lines. | Clear contract | Take `RecordedLogs` | Fixed |

Checked, with nothing to report: module references, `internal` types and schemas; the user, the wallet and the ledger account in
one unit of work; unique indexes behind every check; the password and the national ID in logs and answers; only a hash in the
database; digits of other scripts and line breaks; no package known to be vulnerable. Tried on the real app and fine: Arabic letters, a
password of 1,000,000 characters (0.1 seconds), broken characters (400). The live demo sends `http` on to `https`. A caller
that says it doesn't accept JSON gets some errors as plain text, which is right for what it asked; the web app accepts JSON.
The parts about money, the bank and Next.js don't apply to this task.

**Round 2, 2027-01-01, after the fixes:** the owner chose to fix all four. 0 warnings, all 243 tests passed. The new tests with a
password of only spaces failed before the fix and pass now, and the real app answers 400. All of the code was reviewed again. The
unusual sign-ups (except the one of 1,000,000 characters), the sign-ups at the same moment (5 times), the `READ_COMMITTED_SNAPSHOT`
run, and the checks of the migrations and packages were repeated. **No new findings.** The line numbers above are from before the
fixes.
