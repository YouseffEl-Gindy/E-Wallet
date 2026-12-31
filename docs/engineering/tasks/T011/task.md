# T011: Bank simulator: requests and scenarios

- **Status:** Planned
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

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). The task itself changes no PRD or TDR.

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| Where does the simulator run? | Inside the wallet app, called by real HTTP | 2026-12-31 |
| Where are the bank's records? | Same database, own schema `bank_simulator` | 2026-12-31 |
| How is it controlled? | From a page in the admin area, so only an admin can call the control API | 2026-12-31 |
| What exactly do "Bank unavailable", "Webhook fails" and "Change a stored status" do? | As written in PRD-005 §3 since 2026-12-31 | 2026-12-31 |

## Open questions

None.

## Verification

Filled in by `/implement-task`.

## Review

Filled in by `/code-review-task`.
