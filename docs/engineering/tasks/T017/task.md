# T017: Admin page: branches

- **Status:** Planned
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T009](../T009/task.md)
- **Docs:** [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [TDR-013](../../../TDRs/TDR-013-authentication-and-authorization.md), [TDR-014](../../../TDRs/TDR-014-web-app.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

An admin can see the branches in the web app, add one, and disable one.

**Not in this task:** changing a branch's password or enabling it again, which PRD-007 doesn't include.

## Why

Without a branch, nobody can do a top-up or a withdrawal (PRD-007 §3).

## How

1. A branches page in the admin area, using the addresses from T006: a list with code and state, a form with code and password, and a disable button.
2. Disabling asks for confirmation first, because it can't be undone in the app.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T017-AC-01 | The list shows every branch with its code, and whether it is active or disabled. | PRD-007 §3 | UI |
| T017-AC-02 | A new branch appears in the list after it is added. | PRD-007 §3 | UI |
| T017-AC-03 | An invalid code, a code already used and a short password each show their own message. | AC-AU-14, AC-AU-11 | UI |
| T017-AC-04 | Disabling happens only after the confirmation, and the list then shows the branch as disabled. | AC-AU-08 | UI |
| T017-AC-05 | The password is never shown again after the branch is added. | TDR-013 | UI |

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
