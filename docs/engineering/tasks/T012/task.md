# T012: Bank simulator: delayed webhooks

- **Status:** Planned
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

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

None of its own. The PRDs and TDRs above already decide everything.

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
