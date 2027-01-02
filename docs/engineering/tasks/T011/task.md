# T011: Bank simulator: requests and scenarios

- **Status:** Done
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T006](../T006/task.md)
- **Docs:** [PRD-005](../../../PRDs/PRD-005-bank-simulator.md), [TDR-010](../../../TDRs/TDR-010-bank-simulator-and-webhooks.md), [TDR-017](../../../TDRs/TDR-017-bank-simulator-inside-the-wallet-app.md), [TDR-012](../../../TDRs/TDR-012-data-access-ef-core.md), [TDR-016](../../../TDRs/TDR-016-repository-ci-and-hosting.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

The simulated bank exists inside the wallet app. It receives deposit and withdrawal requests, answers them the way we chose, keeps its own records, and answers status lookups. An admin can choose the scenario and change a stored status through the control API.

**Not in this task:** sending webhooks (T012), the wallet's side of the calls (T014), and the admin page (T019).

## Why

There is no real bank to call. Top-up and withdraw need one that answers what we choose (PRD-005 §2).

## How

1. `src/BankSimulator`: its own project, started by the Host, with its own DbContext and migrations in the schema `bank_simulator` (TDR-017). It references no wallet module, and the boundary test is extended to check both directions.
2. The bank's addresses, which need the secret key: `POST /bank-simulator/requests` (`reference`, `type`, `amountMinor` → `status`, `bankReference`) and `GET /bank-simulator/requests/{reference}`.
3. A unique index on `reference`. A repeated request returns the stored record.
4. In the three scenarios that answer Pending, the record gets a time when its final result is due. When that time has passed, a status lookup returns the final status. The scenario chosen when the request arrived decides, so a later change doesn't touch it. A status changed by hand stays as it was set.
5. The control API, for admins only: `GET` and `PUT /api/bank-simulator/settings` (scenario and webhook delay), `GET /api/bank-simulator/requests` (the 20 latest), `PUT /api/bank-simulator/requests/{reference}/status`.
6. The key comes from configuration. Without it the app doesn't start and names the setting. The **owner** adds it in Azure before the merge.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T011-AC-01 | Scenario Approve answers Approved, and Fail answers Failed. | AC-BS-01 | Integration |
| T011-AC-02 | Pending → Approved, Pending → Failed and "Webhook fails" answer Pending. After the delay, the lookup returns Approved, Failed and Approved. | AC-BS-01, AC-BS-05 | Integration |
| T011-AC-03 | "Bank unavailable" answers 503 to a new request and to a lookup, and records nothing. | AC-BS-01 | Integration |
| T011-AC-04 | Under each scenario, requests with different amounts and types get the same answer. | AC-BS-02 | Integration |
| T011-AC-05 | The same reference twice, also at the same moment, creates one record and returns the same status. | AC-BS-03, AC-WD-06 | Integration |
| T011-AC-06 | A lookup returns the current status, or "not found" for an unknown reference. | AC-BS-06 | Integration |
| T011-AC-07 | With nothing chosen, a request answers Pending and becomes Approved after 5 seconds. | AC-BS-07 | Integration |
| T011-AC-08 | The chosen scenario and delay stay until they are changed, also after a restart. | PRD-005 §4 | Integration |
| T011-AC-09 | A final status can be changed to Approved, Failed or Pending. Changing a request that is still Pending is refused with 422. | AC-BS-09 | Integration |
| T011-AC-10 | Delays of 0 and 300 seconds are accepted. −1 and 301 are rejected with 400. | AC-BS-10 | Integration |
| T011-AC-11 | Without the right key, the bank's addresses answer 401. Without an admin login, the control API answers 401 or 403. | AC-BS-08 | Integration |
| T011-AC-12 | A wallet module that references the simulator project, or the simulator referencing a module, makes a test fail. | TDR-017 | Unit |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). Building it wrote down the header and the setting of the key in [TDR-017](../../../TDRs/TDR-017-bank-simulator-inside-the-wallet-app.md), and the new error code in [TDR-018](../../../TDRs/TDR-018-api-conventions.md).

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| Where does the simulator run? | Inside the wallet app, called by real HTTP | 2026-12-31 |
| Where are the bank's records? | Same database, own schema `bank_simulator` | 2026-12-31 |
| How is it controlled? | From a page in the admin area, so only an admin can call the control API | 2026-12-31 |
| What exactly do "Bank unavailable", "Webhook fails" and "Change a stored status" do? | As written in PRD-005 §3 since 2026-12-31 | 2026-12-31 |
| Three older tests list everything that exists, so they fail with the bank. May they change? | Yes. The schemas become seven, and the admin gets the 4 control addresses. The bank's two addresses must answer 401 to every logged-in user who doesn't have the key | 2027-01-02 |

## Open questions

None.

## Verification

Run on 2027-01-02, on the developer's machine (Windows, SQL Server Express).

| Command or check | Result |
|---|---|
| All tests before any change | .NET: 416 passed. Web: 135 passed. 0 failed, 0 skipped. The web app isn't changed by this task |
| The new integration tests before the code was written | All failed, as they should |
| `dotnet build EWallet.slnx -c Release` | Succeeded, 0 warnings |
| All .NET tests, one run per test project | 500 passed, 0 failed, 0 skipped |
| `dotnet ef migrations has-pending-model-changes` (BankSimulator) | No changes since the last migration |
| Eight protections broken on purpose in temporary copies | The tests failed each time, as they should: the key, the same reference at the same moment, the moment when a result is final, the 503 for a lookup, a request that is still Pending, no antiforgery token for the bank, only for admins, the final status of "Webhook fails" |
| The app on a new, separate database, called with `curl` | A deposit answered Pending, and the lookup after 5 seconds Approved. The same reference again gave the same record. An admin changed it to Failed. The unavailable bank answered 503, a delay of 301 got 400, a call without the key or the login 401. The key wasn't in the log |
| Test databases left after the runs | 0 |

| Criterion | Test (in `BankSimulatorTests`, unless another class is named) | State |
|---|---|---|
| T011-AC-01 | `Answers_at_once`, `BankRequestTests.Status_of_each_scenario` | Passed |
| T011-AC-02 | `Answers_later`, `Delay_of_zero`, `BankRequestTests` | Passed |
| T011-AC-03 | `Unavailable` | Passed |
| T011-AC-04 | `Answer_never_depends_on_the_request` | Passed |
| T011-AC-05 | `Same_reference_again`, `Same_reference_at_the_same_moment` | Passed |
| T011-AC-06 | `Unknown_reference`, `Answers_later` | Passed |
| T011-AC-07 | `Default_and_restart` | Passed |
| T011-AC-08 | `Default_and_restart` | Passed |
| T011-AC-09 | `Changes_a_final_status`, `Refuses_to_change_a_pending_request` | Passed |
| T011-AC-10 | `Limits_of_the_delay`, `RequestTests` | Passed |
| T011-AC-11 | `Refuses_a_wrong_key`, `Key_opens_only_the_bank`, `ApiProtectionTests.Each_role_reaches_only_its_own_endpoints`, `ApiProtectionTests.Only_the_listed_endpoints_are_open` | Passed |
| T011-AC-12 | `BoundaryTests` (the simulator), `ModuleTests` (each module) | Passed |

Also tested: the app doesn't start without the key (`StartupFailureTests.Missing_bank_key_stops_startup`); wrong fields; the list of the 20 latest
requests; the database refuses wrong values.

**Before the merge, the owner** adds the setting `Bank__ApiKey` in Azure, a long random text, or the app doesn't start. On the
developer's machine it is a user secret ([README](../../../../README.md#run-it)).

**For the next tasks:**

- T012: each request keeps its scenario and `FinalAt`, the time when its webhook is due. Nothing says yet whether a webhook was sent.
- T014: the wallet sends the key in the header `X-Api-Key`, from the same setting `Bank:ApiKey`. `reference` must be a GUID. Anything else
  that is wrong in a request answers 400.
- T019: the scenarios are `Approve`, `Fail`, `PendingThenApproved`, `PendingThenFailed`, `WebhookFails` and `BankUnavailable`. The list is an
  array with `reference`, `bankReference`, `type`, `amountMinor`, `status` and `receivedAt`. The address to change a status answers 204, or
  422 `bank_request_pending`. A request that was set to Pending by hand can't be changed again, because PRD-005 §3 only allows it for a final status.
- Tests use `Bank.cs` to call the bank, and `SameMoment.cs` for requests at the same moment.

## Review

**Round 1, 2027-01-02:** all changed and new files, against the TDRs and the review checklist. A Release build gave 0 warnings, and all 500
.NET tests passed. The app also ran on a separate database and got unusual requests.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Should fix | `BankSimulatorTests.cs:57`, `:182`, `:332` | The tests move the app's clock, but it also runs on with the real time. The test of the default delay fails when the computer needs more than 5 seconds between two calls, and the test of the list when it stops for 50 seconds. A failure like that blocks a merge or a deployment without a real reason. | Checklist, tests: not dependent on the real clock | Let a test stop the app's clock, so that only the test moves it. The limits can then be checked exactly | Fixed |
| 2 | Optional | `BankKeyHandler.cs:29` | The comment says that every wrong key takes the same time. That is only true for keys of the same length. It is safe, because the length of a long random key tells nothing useful. | The comment says something else than the code does | Correct the comment | Fixed |
| 3 | Optional | `BankSimulatorDbContext.cs:48` | The comment says that migrations never undo what we choose. If someone changes the defaults in the code later, the new migration overwrites the chosen scenario and delay. | EF Core docs, `HasData` | Say that in the comment | Fixed |
| 4 | Optional | `BoundaryTests.cs:42` | The test of the schema reads EF Core's internal names, and is hard to read. | Checklist: easy to maintain | Use EF Core's `GetSchema()` | Fixed |

Checked, with nothing else to report: every criterion; the answers come only from the scenario; the same reference, also 40 times at once; the
key before anything else, for both addresses; only admins in the control API, with an antiforgery token; no reference in either direction; `internal`
types; its own connection and schema; amounts are `long`; the migration; no new package, and none known to be vulnerable; the key isn't in the log.
Unusual requests (a fraction, a too large number, an empty body, broken JSON, two keys) get 400 or 401, never 500.

**Round 2, 2027-01-02, after the fixes:** the owner chose to fix all four. On a computer made slow on purpose, the old test of the default delay
failed and the new one passed. A Release build gave 0 warnings, and all 500 .NET tests passed in the same run as on GitHub. An earlier run, split into
parts that ran side by side, had two timeouts of SQL Server Express, because too many databases were created at once. They had nothing to do with this
code. All of the code was reviewed again. **No new findings.** The line numbers above are from before the fixes.
