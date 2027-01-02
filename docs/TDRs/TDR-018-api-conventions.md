# TDR-018: API Conventions

- **Status:** Accepted
- **Date:** 2026-12-31 (revised 2027-01-02)
- **Related:** [TDR-001](TDR-001-dotnet-backend.md), [TDR-003](TDR-003-modular-monolith.md), [TDR-006](TDR-006-idempotency-and-concurrency.md), [TDR-013](TDR-013-authentication-and-authorization.md)

## Context

The records fix a few answers (202 for top-up and withdraw, 200 for P2P, 409 for a repeated key), but not where endpoints live, what an error looks like, or how request forgery is stopped. Every endpoint needs the same rules.

## Decision (Agreed)

| Detail | Decision |
|---|---|
| Where endpoints live | Each module owns its endpoints, under `/api`. The Host only connects them. |
| Error format | .NET's standard **ProblemDetails**, plus a fixed `code` that the web app reads. The text can change; the code doesn't. |
| Request forgery (CSRF) | ASP.NET Core's built-in **antiforgery token**. One address hands out the token and works without a login, because sign-up and login need it too. It is sent in the header `RequestVerificationToken`. A token belongs to who is logged in, so the web app gets a new one after every login, logout, or session that ended. |
| Long lists | 20 at a time. The answer has `next`, which is sent back as `after` to get the following 20. It is null on the last page. There are no page numbers: a new row that arrives in between would move the others, and one would be shown twice. |

| Status | When |
|---|---|
| 200 / 202 | Done / accepted and Pending |
| 400 | The input is invalid (missing field, amount outside the limits, wrong phone number format), or the antiforgery token is missing or wrong |
| 401 | Not logged in |
| 403 | Logged in, but this role may not do it |
| 404 | No such wallet, or a transaction that isn't yours. The answer is the same as for one that doesn't exist |
| 409 | Repeated idempotency key, with the original transaction's ID and status ([TDR-006](TDR-006-idempotency-and-concurrency.md)); or a phone number, national ID or branch code that is already used |
| 422 | A business rule says no: not enough available balance, sending to yourself, identity not confirmed |

**Derived, for the owner to confirm:** 401 and 403, 400 for a missing or wrong antiforgery token, and 409 for a phone number, national ID or branch code that is already used. The other rows are Agreed.

### The codes

A code is lowercase words with underscores that say what is wrong, and it never changes. Each task that adds one adds it here.

| Code | Status | Meaning |
|---|---|---|
| `invalid_input` | 400 | One or more fields are wrong. `errors` has the messages of each field, by its JSON name |
| `invalid_antiforgery_token` | 400 | The antiforgery token is missing or wrong. Get a new one and try again |
| `wrong_credentials` | 401 | The login is refused: an unknown user name or a wrong password. The answer is the same for both |
| `account_locked` | 401 | The login is refused, also with the right password, because of 5 wrong ones. Try again later |
| `branch_disabled` | 401 | The password is right, but an admin has disabled this branch |
| `wallet_not_found` | 404 | No wallet has this phone number |
| `phone_number_used` | 409 | The phone number already has an account |
| `national_id_used` | 409 | The national ID number already has an account |
| `idempotency_key_used` | 409 | This wallet already has an operation with this key. `transactionId` and `transactionStatus` say what happened to it (`status` is the HTTP status) |
| `branch_code_used` | 409 | The branch code is already used. Capital and small letters count as the same |
| `insufficient_funds` | 422 | The amount is more than the available balance |
| `transfer_to_self` | 422 | The recipient is the sender |
| `bank_request_pending` | 422 | The status of a request at the simulated bank can only be changed when it is final |

An error without a code of its own gets the HTTP name of its status: `bad_request` for a request that can't be read, `unauthorized` for one without a login,
`forbidden` for a role that may not do it, `not_found`, `method_not_allowed`, `unsupported_media_type`, `internal_server_error`, and `service_unavailable` for the simulated bank when it is unavailable.

## Consequences

- The web app handles errors in one place, by `code`.
- The bank's webhook doesn't use the antiforgery token: it is called by the bank, not by a browser, and is protected by its signature.

## Alternatives considered

| Option | Why not |
|---|---|
| 400 for every rejection | Logs and tools can't tell a typing mistake from a refused operation. |
| 403 for another person's transaction | Tells the caller that the transaction exists. |
