# T015: Receive the bank's webhook

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T012](../T012/task.md), [T014](../T014/task.md)
- **Docs:** [TDR-010](../../../TDRs/TDR-010-bank-simulator-and-webhooks.md), [TDR-009](../../../TDRs/TDR-009-retry-and-fault-tolerance.md), [PRD-002](../../../PRDs/PRD-002-top-up.md), [PRD-001](../../../PRDs/PRD-001-e-wallet-overview.md), [architecture](../../../engineering/architecture.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

The wallet receives the bank's webhook, checks that it really comes from the bank, stores it, and applies the result. After this task a top-up finishes by itself under the default scenario, Pending → Approved.

**Not in this task:** lost webhooks, which reconciliation finds (T020).

## Why

The bank answers later (BR-09), and nobody else may be able to say "Approved".

## How

1. **BankIntegration:** `POST /api/bank/webhook`, open without a login and without the antiforgery token, because it is protected by its signature (TDR-010).
2. The signature is checked on the raw body before anything else happens.
3. A `ReceivedWebhooks` table with the raw body and the time.
4. The result goes through `ApplyBankResult`. The answer is 200 only after everything is saved.
5. An unknown reference is stored, logged as an error, and answered with 200.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T015-AC-01 | A signed Approved webhook completes a Pending top-up and credits the wallet. A signed Failed one makes it Failed. | AC-TU-03, AC-TU-04 | Integration |
| T015-AC-02 | The same webhook twice, also at the same moment, credits the wallet once, and both get 200. | AC-TU-05 | Integration |
| T015-AC-03 | A webhook for a Completed or Failed transaction changes nothing and gets 200. | AC-GEN-08 | Integration |
| T015-AC-04 | A webhook without a signature, with a wrong one, or with a changed body gets 401, and nothing is stored or changed. | TDR-010 | Integration |
| T015-AC-05 | A signed webhook with an unknown reference is stored and logged as an error, changes nothing and gets 200. | TDR-010 | Integration |
| T015-AC-06 | Every accepted webhook is stored with its raw body and time. | TDR-010 | Integration |
| T015-AC-07 | If saving fails, the answer isn't 2xx and the transaction doesn't change. | TDR-010 | Integration |
| T015-AC-08 | The whole path with the real simulator: a top-up under Pending → Approved becomes Completed, and one under Pending → Failed becomes Failed. | AC-BS-04 | Integration |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| What happens with a signed webhook for an unknown reference? | Stored, logged as an error, nothing changes, answered 200 | 2026-12-31 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
