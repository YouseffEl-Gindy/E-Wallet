# T012: Bank simulator: delayed webhooks

- **Status:** Done
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T011](../T011/task.md)
- **Docs:** [PRD-005](../../../PRDs/PRD-005-bank-simulator.md), [TDR-010](../../../TDRs/TDR-010-bank-simulator-and-webhooks.md), [TDR-008](../../../TDRs/TDR-008-background-worker-technology.md), [TDR-017](../../../TDRs/TDR-017-bank-simulator-inside-the-wallet-app.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

When the simulator has answered Pending, it sends the final result later as a signed webhook, like a real bank.

**Not in this task:** receiving the webhook in the wallet (T015). Until then the wallet has no address for it, so the simulator's calls fail and are only logged.

## Why

The bank answers later (BR-09). The delay and the lost webhook must be real to be tested (PRD-005).

## How

1. A `BackgroundService` in the simulator that wakes up when the next webhook is due, or when a new one is saved. On start it first checks the table (TDR-008).
2. The body is the one in TDR-010: `reference`, `bankReference`, `status`, `occurredAt`. It is signed with HMAC-SHA256 and a shared secret, and the signature is sent in a header.
3. Each webhook is tried once, and the result of the try is saved.
4. The webhook address and the secret come from configuration. Without them the app doesn't start and names the setting. The **owner** adds them in Azure before the merge.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T012-AC-01 | In both Pending scenarios, one webhook with the final status arrives after the chosen delay, and not before. | AC-BS-04 | Integration |
| T012-AC-02 | With nothing chosen, an Approved webhook arrives after 5 seconds. | AC-BS-07 | Integration |
| T012-AC-03 | Under "Webhook fails", Approve and Fail, no webhook is sent. | AC-BS-05, AC-BS-01 | Integration |
| T012-AC-04 | The signature can be checked with the shared secret, and changing one character of the body makes it wrong. | TDR-010 | Unit |
| T012-AC-05 | A webhook that gets an error or no answer isn't sent again, and doesn't stop the next one. | TDR-010 | Integration |
| T012-AC-06 | A webhook that was due while the app was stopped is sent after the app starts. | TDR-008 | Integration |
| T012-AC-07 | Changing a stored status never sends a webhook. | AC-BS-09 | Integration |
| T012-AC-08 | When nothing is due, the sender doesn't query the database. | TDR-008 | Integration |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). Building it wrote down the header, the settings and "saved before sending" in [TDR-010](../../../TDRs/TDR-010-bank-simulator-and-webhooks.md).

## Decisions

None of its own. The PRDs and TDRs above already decide everything.

## Open questions

None.

## Verification

Run on 2027-01-02, on the developer's machine (Windows, SQL Server Express).

| Command or check | Result |
|---|---|
| All tests before any change | .NET: 513 passed. Web: 135 passed. 0 failed, 0 skipped |
| The new integration tests before the code was written | All 31 failed, as they should |
| `dotnet build EWallet.slnx -c Release` | Succeeded, 0 warnings |
| All tests at the end, after the review, one run per test project | .NET: 551 passed. Web: 135 passed. 0 failed, 0 skipped |
| `dotnet ef migrations has-pending-model-changes` (BankSimulator) | No changes since the last migration |
| Ten protections broken on purpose in temporary copies | The tests failed each time, as they should: the try is saved before sending, waiting until the app has started, not at the due moment itself, no redirect, no regular checking, only the two scenarios, the scenario's status and not the changed one, going on after a database error, waking up for a new request, also when saving it ends with an error |
| The app on a new, separate database, with a small Node.js server as the wallet | The webhook arrived 5 seconds after the request, and the server's own code found the signature right. One that was due while the app was stopped arrived after the restart. Sent to the wallet itself, which has no address yet, it got 400 and one warning in the log. No secret was in the log |
| Test databases left after the runs | 0 |

| Criterion | Test (in `WebhookTests`, unless another class is named) | State |
|---|---|---|
| T012-AC-01 | `Arrives_after_the_delay` | Passed |
| T012-AC-02 | `Default` | Passed |
| T012-AC-03 | `Sends_nothing` | Passed |
| T012-AC-04 | `WebhookSignatureTests` | Passed |
| T012-AC-05 | `Tried_once` | Passed |
| T012-AC-06 | `Due_while_the_app_was_stopped` | Passed |
| T012-AC-07 | `Changed_status`, `Changed_before_it_is_sent` | Passed |
| T012-AC-08 | `Rests_when_nothing_is_due` | Passed |

Also tested: the app doesn't start without the two settings or with a wrong address (`StartupFailureTests`); a webhook interrupted by a stop isn't
sent twice; the sender goes on after a database error; stopping the app during a query is a normal stop; a request that was saved with an error still
sends its webhook; the database refuses wrong values.

**Before the merge, the owner** adds `Bank__WebhookUrl` and `Bank__WebhookSecret` in Azure, or the app doesn't start. On the developer's machine
they are user secrets ([README](../../../../README.md#run-it)).

**For the next tasks:**

- T015: the signature is in the header `X-Signature`, as 64 small hexadecimal characters, over the raw body. The secret is `Bank:WebhookSecret`.
  With a delay of 0, the webhook can arrive before the wallet has saved the bank's Pending answer.
- Tests: `RunningApp.Webhooks` receives the webhooks of its app, and `MovableClock` now also wakes up what waits with the app's clock.

## Review

**Round 1, 2027-01-02:** all changed and new files, against the TDRs and the review checklist. A Release build from scratch gave 0 warnings. All
549 .NET tests and 135 web tests passed on this same code. Two suspicions were tried in a temporary copy.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Should fix | `WebhookSender.cs:53` | When the app stops while the sender waits for the database, a normal stop looks like a crash: the log says "BackgroundService failed" and has a Critical line. SqlClient reports the cancelled query as a `SqlException`, and the sender only expects a cancellation. Proven with a locked table. | TDR-008, Shutdown; SqlClient source | When the app is stopping, end as cancelled, whatever the error is. Add a test that stops the app during a query | Fixed |
| 2 | Must fix | `SimulatedBank.cs:44` | The sender is also woken up when saving ends with an error, because the request may be saved anyway. It works (tried), but no test fails if someone removes it, and then such a webhook would wait for the next request or restart. | Checklist, tests: failures are covered | Add a test where the save succeeds and then reports an error | Fixed |
| 3 | Optional | `BankRequest.cs:57` | The comment says that an empty result after a try means that the app stopped. It is also empty when the result couldn't be saved. | The comment says something else than the code does | Correct the comment | Fixed |

Checked, with nothing else to report: every criterion; each webhook at most once, also after a crash; not before the delay, with the limits 0 and 300;
the status comes from the scenario; the signature covers exactly the bytes that are sent; no redirect, and 10 seconds at most; the secret isn't in the
log; the sender has its own scope and only its own schema, and the simulator still references no project; `internal` types; times from `TimeProvider`, in
UTC; the migration only adds empty columns and matches the code; no new package, and none known to be vulnerable; the README and TDR-010 match the code.

**Round 2, 2027-01-02, after the fixes:** the owner chose to fix all three. The test of finding 1 failed before the fix and passes now. The test of
finding 2 fails when the sender is only woken up after a successful save. A Release build gave 0 warnings, and all 551 .NET tests and 135 web tests
passed. All of the code was reviewed again. **No new findings.** The line numbers above are from before the fixes.
