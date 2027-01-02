# T018: Branch pages

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T009](../T009/task.md), [T016](../T016/task.md)
- **Docs:** [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [PRD-002](../../../PRDs/PRD-002-top-up.md), [PRD-003](../../../PRDs/PRD-003-withdraw.md), [TDR-014](../../../TDRs/TDR-014-web-app.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

A branch employee can do a top-up and a withdrawal in the web app, and see on the same screen when the operation is Completed or Failed.

**Not in this task:** a list of the branch's operations (WA-08).

## Why

The branch area is where cash in and cash out happen (WA-06). With this task all three operations can be used by hand under the default scenario.

## How

1. Top-up page: phone number and amount.
2. Withdraw page: first the phone number, which shows the saved national ID number. The employee compares it with the card and marks it confirmed or not confirmed. The amount can only be sent after "confirmed".
3. Status page for each operation, at its own address. It asks for the status every 3 seconds until the operation is finished.
4. The status page says what to do with the cash: top-up Failed → give the cash back; withdrawal Completed → hand over the cash; withdrawal Failed → no cash (PRD-002 §3, PRD-003 §3).
5. The idempotency key is created when the form opens (TDR-014).

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T018-AC-01 | After sending a top-up, the page shows Pending, then Completed or Failed without a refresh. | AC-WA-02, WA-06 | UI |
| T018-AC-02 | After a refresh, the status page still shows the operation. | AC-WA-03 | UI |
| T018-AC-03 | The withdraw page shows the saved national ID number, and nothing can be sent until it is marked confirmed. | AC-WD-10, WA-06 | UI |
| T018-AC-04 | When it is marked "not confirmed", the withdrawal stops, and nothing is sent to the API. | PRD-003 §2 | UI |
| T018-AC-05 | "Hand over the cash" is shown only for a Completed withdrawal, and "give the cash back" only for a Failed top-up. | PRD-002 §3, PRD-003 §3 | UI |
| T018-AC-06 | A Failed operation says whether the bank declined it, couldn't be reached (try again), or there was a technical error. | WA-05 | UI |
| T018-AC-07 | No wallet, not enough available balance, and an amount outside the limits each show their own message. | AC-TU-08, AC-WD-01, AC-GEN-09 | UI |
| T018-AC-08 | A double click sends one request. When the answer is lost and the employee sends the form again, the same key is sent, and the employee sees one operation. | TDR-014 | UI |
| T018-AC-09 | A disabled branch is sent to the staff login. | AC-AU-08 | UI |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| Does the branch get a list of its operations? | No, a status page per operation | 2026-12-31 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
