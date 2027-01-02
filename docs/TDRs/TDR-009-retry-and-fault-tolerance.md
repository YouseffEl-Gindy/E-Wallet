# TDR-009: Retry and Fault Tolerance for Bank Communication

- **Status:** Accepted
- **Date:** 2026-12-18 (revised 2027-01-02)
- **Related:** [TDR-007](TDR-007-transactional-outbox.md), [TDR-008](TDR-008-background-worker-technology.md), [TDR-010](TDR-010-bank-simulator-and-webhooks.md), [TDR-011](TDR-011-reconciliation-job.md)

## Context

Calls to the bank can fail in the middle: the bank is down, the network drops, the request times out, or our app crashes
after sending. The owner wants the worker to be **fault tolerant**: when a request fails, it retries. But it must not
retry forever, because a customer is waiting for the result.

## Decision

### Agreed
- The worker retries bank requests that did not go through, a **limited number of times**.
- After the last failed attempt, the operation becomes **Failed**, and the customer is asked to do it again.
- If the bank itself answers **Failed**, there is no retry: the operation is Failed.
- Nothing may be lost when a failure happens in the middle.

### Details (Agreed)

**1. Two kinds of failure: only technical failures are retried.**

| Kind | Examples | What happens |
|---|---|---|
| Technical (transient) | Connection refused, timeout, HTTP 5xx, HTTP 429 | Retry later, up to the limit in point 3. The transaction stays Pending meanwhile. |
| Business answer from the bank | Bank answers **Failed** (declined) | **Not retried.** The transaction becomes Failed (Agreed). Reconciliation can still change it if the bank's record later says otherwise. |
| Bad request from us | HTTP 4xx other than 429 | Not retried (retrying can't fix it). The transaction becomes Failed at once with the reason "technical error", any hold is released, the outbox message is marked **Abandoned**, and an error is logged because it means a bug on our side. |

**2. Retry schedule: exponential backoff.** Waits grow after each failed attempt:
5 s, 10 s, 20 s, 40 s. The attempt count, next attempt time and last error are saved on the
outbox row, so the schedule survives restarts.

**3. Attempt limit (Agreed).** **5 attempts** in total, the first one included.
With the waits above, the customer gets a final answer in about **1 to 2 minutes** (75 seconds of waiting, plus up to
10 seconds for each attempt that times out). That is long enough for a short network problem, and short enough for
someone waiting at a branch.

After the 5th failed attempt, the worker does this:

1. It asks the bank for the **status** of this reference, once. This matters because a timeout doesn't tell us whether
   the bank received the request.
2. If the bank knows the request, the worker uses the bank's answer and the operation continues normally.
3. If the bank has no record of it, or still can't be reached, the operation becomes **Failed** with the reason "bank
   unreachable", any hold is released, and the outbox message is marked **Abandoned**. All in one database transaction.

**Remaining risk:** if an attempt timed out *and* the bank still can't be reached in step 1, the bank may have done the
operation while we say Failed. Reconciliation finds this later and changes our status to the bank's. If the customer
already repeated the operation, both will then count, and an admin settles it with
the customer ([PRD-006 §4](../PRDs/PRD-006-reconciliation.md)).

**4. Safe resending.** Because a request may reach the bank even when we saw a timeout, every resend uses the **same
transaction reference**, and the bank ignores duplicates ([TDR-010](TDR-010-bank-simulator-and-webhooks.md)).

**5. HTTP timeout.** Every bank call has an explicit timeout of 10 seconds, so a hanging bank can't block the worker for
longer than that. Because requests are sent one by one, many waiting requests during an outage make the 1 to 2 minutes
longer. That is acceptable for now; sending several at once is a possible later improvement.

**6. Results that arrive more than once.** Webhooks, the worker's immediate answer and reconciliation can all deliver
the same result. Applying a result is idempotent: it only changes a transaction that is still **Pending** (a
conditional update on status), so the first one wins and the others change nothing.

**7. Lost results.** If the request was delivered but the final result never comes back (lost webhook), the worker's
job is done; the **reconciliation job** ([TDR-011](TDR-011-reconciliation-job.md)) finds and fixes it.

**8. Database hiccups.** SQL Server transient errors are retried with EF Core's SQL Server retrying execution strategy.
Because we use explicit transactions, each unit of work is wrapped in the execution strategy, so the whole transaction
is retried, not just one statement. When the connection is lost (Agreed, 2027-01-02):

- **Before the commit:** nothing is saved, so the whole work runs again.
- **During the commit:** nobody knows whether everything was saved or nothing. The work is **never** run again, because
  that could move the money twice. The caller hears that the result is unknown. An operation that moves or holds money
  then checks what was saved, and answers with that. Any other one, such as a sign-up, answers with an error, and
  repeating it is safe.
- **While cleaning up the transaction:** this error never replaces the first one. If everything was already saved, the
  operation counts as done. The cleanup error is written to the log as a warning.

## Consequences

- No request is lost silently: it is either acknowledged by the bank, or ends as Failed and the customer knows.
- No double processing: duplicate detection at the bank plus the "only if still Pending" rule on our side.
- During a long bank outage, top-ups and withdrawals end as Failed after 1 to 2 minutes, instead of staying Pending. P2P keeps working, because it doesn't need the bank.

## Alternatives considered

| Option | Why not |
|---|---|
| In-memory retries only (e.g. HTTP resilience handler) | Retries are lost on restart. Could be added later for quick retries within one attempt, but the outbox stays the source of truth. |
| Retry forever | Rejected in review: the customer's operation would hang with no answer. |
| Retry business declines too | A decline usually won't change by retrying, and the customer would wait for nothing. |
