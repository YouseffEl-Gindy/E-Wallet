# T014: Outbox worker

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T011](../T011/task.md), [T013](../T013/task.md)
- **Docs:** [TDR-007](../../../TDRs/TDR-007-transactional-outbox.md), [TDR-008](../../../TDRs/TDR-008-background-worker-technology.md), [TDR-009](../../../TDRs/TDR-009-retry-and-fault-tolerance.md), [TDR-010](../../../TDRs/TDR-010-bank-simulator-and-webhooks.md), [TDR-017](../../../TDRs/TDR-017-bank-simulator-inside-the-wallet-app.md), [PRD-002](../../../PRDs/PRD-002-top-up.md), [architecture](../../../engineering/architecture.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

A background worker takes the requests from the outbox and sends them to the bank, one by one. It retries when the bank can't be reached, and gives up after 5 attempts. When the bank answers Approved or Failed at once, the worker applies the result.

After this task a top-up can finish under the scenarios Approve and Fail.

**Not in this task:** webhooks (T015). Until T015 is merged, the scenarios that answer Pending leave the top-up Pending.

## Why

Bank communication must never be lost (BR-08), and a customer waiting at a branch needs an answer within 1 to 2 minutes (TDR-009).

## How

1. **BankIntegration:** `IBankClient` with create request and get status, over HTTP with the secret key and a timeout of 10 seconds. The bank's address comes from configuration.
2. `OutboxDispatcher`, a `BackgroundService` that wakes up when a new message is committed or when the next retry is due. On start it first checks the table (TDR-008).
3. The rules of TDR-009: technical errors wait 5, 10, 20 and 40 seconds; 5 attempts in total; then one status check; then Failed with "bank unreachable" and the message Abandoned. HTTP 4xx except 429 is Failed at once with "technical error", the message Abandoned, and an error in the log.
4. When the bank answers, the message is marked Sent and the bank reference is saved. A final answer goes through `ApplyBankResult` in the same database transaction.
5. Without the bank's address the app doesn't start and names the setting. The **owner** adds it in Azure before the merge.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T014-AC-01 | Under Approve, a top-up becomes Completed. Under Fail, it becomes Failed and isn't sent again. | AC-TU-03, AC-TU-04 | Integration |
| T014-AC-02 | When the bank answers Pending, the message is Sent and the transaction stays Pending. | TDR-007 | Integration |
| T014-AC-03 | While the bank is unreachable, the transaction stays Pending and the waits are 5, 10, 20 and 40 seconds. If the bank is back before the last attempt, the top-up goes through. | AC-TU-06 | Integration |
| T014-AC-04 | After the 5th failed attempt and one status check without an answer, the transaction is Failed with "bank unreachable", the message is Abandoned, and no balance changes. | AC-TU-09 | Integration |
| T014-AC-05 | If the status check after the 5th attempt finds the request at the bank, the bank's answer is used. | TDR-009 | Integration |
| T014-AC-06 | A 400 from the bank makes the transaction Failed at once with "technical error", the message Abandoned, and writes an error to the log. A 429 is retried. | TDR-009 | Integration |
| T014-AC-07 | A bank that doesn't answer is given up after 10 seconds, and it counts as a failed attempt. | TDR-009 | Integration |
| T014-AC-08 | If the app stops after the bank got the request but before the message is marked Sent, the message is sent again after the start, and the bank has one record. | TDR-007, AC-BS-03 | Integration |
| T014-AC-09 | A message waiting for a retry doesn't hold up the others, and two messages are never sent at the same time. | TDR-008 | Integration |
| T014-AC-10 | If applying the result fails, the message isn't marked Sent. | TDR-007 | Integration |
| T014-AC-11 | A new top-up is sent without waiting for a timer, and with an empty outbox the worker doesn't query the database. | TDR-008 | Integration |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| How often does the worker check for work? | It wakes up only when needed (TDR-008) | 2026-12-31 |
| What happens on an HTTP 4xx from the bank? | Message Abandoned, reason "technical error" | 2026-12-31 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
