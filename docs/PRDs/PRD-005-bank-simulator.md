# PRD-005: Bank Simulator

- **Status:** Approved by the owner (2026-12-27)
- **Date:** 2026-12-18 (revised 2026-12-18)
- **Related:** [PRD-002](PRD-002-top-up.md), [PRD-003](PRD-003-withdraw.md), [PRD-006](PRD-006-reconciliation.md), [TDR-010](../TDRs/TDR-010-bank-simulator-and-webhooks.md)

## 1. Why a simulator

No real bank API is available yet. The bank is an **external system** that holds the **company's single account**.
We build a **simulator** in its place. The wallet talks to it exactly as it would talk to a real bank, so it can be
replaced by a real bank later. **(Agreed)**

## 2. The most important rule: we choose the answers

The simulator **does not decide by itself** and does **not** choose its answer from the request's content (such as
the amount). **We tell it** how to answer, through a set of options. For example: "this time answer Failed", "answer
Approved", "answer Pending", "make the webhook fail". **(Agreed)**

## 3. Options we can choose from (scenarios)

| Scenario | What the simulator does | Tag |
|---|---|---|
| Approve | Answers **Approved** immediately. | Agreed |
| Fail | Answers **Failed** immediately. | Agreed |
| Pending → Approved | Answers **Pending**, then sends an **Approved** webhook after the delay. | Agreed |
| Pending → Failed | Answers **Pending**, then sends a **Failed** webhook after the delay. | Agreed |
| Webhook fails | Answers **Pending**, but the webhook is **never delivered** (simulates the webhook call failing). Its own record still becomes **Approved** after the delay, so reconciliation can find it. | Agreed ("the hook API falls") |
| Bank unavailable | Answers **503** (server error) at once, to new requests and to status lookups, and records nothing. So the worker's retries, and giving up after the last attempt, can be tested. | Agreed |
| Change a stored status | Changes the status of a request already in the bank's records (e.g. Approved → Failed), so reconciliation's correction can be tested. Only for a request that already has a final status; the new status can be Approved, Failed or Pending. It never sends a webhook. | Agreed |

The list can grow; any new option is added here first.

## 4. How we choose

- The simulator has a small **control API** where we set the **current scenario**. We use it from a **page in the admin
  area** of the web app, and only an admin can call it. **(Agreed)**
- The chosen scenario applies to **every following request until we change it**. If nothing has been chosen, the
  default is **Pending → Approved**. **(Agreed)**
- The **webhook delay** is also an option we choose here (§6). **(Agreed)**
- "Change a stored status" is a separate control call that takes a request reference and a new status. The page lists the
  **20 latest bank requests**, so we can pick one. **(Agreed)**

## 5. What else the simulator does

| ID | Behavior | Tag |
|---|---|---|
| BS-01 | Receives **deposit** (top-up) and **withdrawal** requests for the company's account from the wallet. | Agreed |
| BS-02 | Answers each request with **Approved**, **Pending** or **Failed**, according to the chosen scenario. | Agreed |
| BS-03 | For **Pending**, sends the final result **later** by calling the wallet's **webhook**, like a real bank. | Agreed |
| BS-04 | Keeps its own record of every request and its status: "the bank's records" used by reconciliation. | Agreed |
| BS-05 | Lets the wallet **ask for the status** of a request by its reference (used by reconciliation). | Agreed |
| BS-06 | If the **same request arrives twice** (same reference, because the worker retried), it doesn't process it again; it returns the status it already has. | Agreed |
| BS-07 | Doesn't track the company account's balance; the outcome comes only from the chosen scenario. | Agreed |

## 6. Webhook delay

The delay is **one of the simulator's options**: we choose it, the same way we choose the scenario. **(Agreed)**
If we don't choose one, the default is **5 seconds**. It can be from **0 to 300 seconds**. **(Agreed)**

## 7. Acceptance criteria

| ID | Criterion |
|---|---|
| AC-BS-01 | After choosing each scenario in §3, the next request produces exactly the described behavior. |
| AC-BS-02 | The answer never depends on the amount or any other request field. |
| AC-BS-03 | Sending the same reference twice creates only one record at the bank and returns the same status. |
| AC-BS-04 | In Pending scenarios, the webhook arrives after the chosen delay with the final status. |
| AC-BS-05 | In "Webhook fails", no webhook arrives, but the status lookup returns the final status. |
| AC-BS-06 | The status lookup returns the bank's current status, or "not found" for an unknown reference. |
| AC-BS-07 | With nothing chosen, a request gets Pending, then an Approved webhook after the default delay. |
| AC-BS-08 | Only an admin can call the control API. The bank's own addresses refuse a call without the right key. |
| AC-BS-09 | Changing the status of a request that is still Pending is refused; changing a final one sends no webhook. |
| AC-BS-10 | A webhook delay of 0 and of 300 seconds is accepted; a negative one and 301 are refused. |
