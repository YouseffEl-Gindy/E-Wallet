# Tasks: Plan and Order

One task = one responsibility = one pull request. Do them in this order; each one only needs tasks above it.
A task's current status is in its own file.

| Task | What it adds | Depends on |
|---|---|---|
| [T001](T001/task.md) | Project setup, CI and deployment | none |
| **A. Money and accounts** | | |
| [T002](T002/task.md) | Ledger accounts and balanced entries | T001 |
| [T003](T003/task.md) | Ledger holds and available balance | T002 |
| [T004](T004/task.md) | Customer sign-up | T002 |
| [T005](T005/task.md) | Customer login and session | T004 |
| [T006](T006/task.md) | Staff login and branches | T005 |
| **B. P2P** | | |
| [T007](T007/task.md) | P2P transfer | T003, T005 |
| [T008](T008/task.md) | Customer balance, status and history | T007 |
| [T009](T009/task.md) | Web app setup, sign-up and login pages | T006 |
| [T010](T010/task.md) | Customer pages | T008, T009 |
| **C. Bank, top-up and withdraw** | | |
| [T011](T011/task.md) | Bank simulator: requests and scenarios | T006 |
| [T025](T025/task.md) | A cleanup error never hides a lost connection (a fix in `Shared`). **Done before T012** | T002 |
| [T012](T012/task.md) | Bank simulator: delayed webhooks | T011 |
| [T013](T013/task.md) | Top-up | T006, T007 |
| [T014](T014/task.md) | Outbox worker | T011, T013 |
| [T015](T015/task.md) | Receive the bank's webhook | T012, T014 |
| [T016](T016/task.md) | Withdraw | T003, T015 |
| **D. Staff pages** | | |
| [T017](T017/task.md) | Admin page: branches | T009 |
| [T018](T018/task.md) | Branch pages | T009, T016 |
| [T019](T019/task.md) | Admin page: bank simulator | T009, T012 |
| **E. Reconciliation** | | |
| [T020](T020/task.md) | Reconciliation: finish stuck operations | T016 |
| [T021](T021/task.md) | Reconciliation: corrections and discrepancies | T020 |
| [T022](T022/task.md) | Admin page: corrections and discrepancies | T017, T021 |
| **F. All transactions, then the final check** | | |
| [T024](T024/task.md) | Admin page: all transactions. **Done before T023** | T008, T016, T017 |
| [T023](T023/task.md) | Try everything on the demo | T010, T018, T019, T022, T024 |

## What can be tried by hand, and when

| After | What works |
|---|---|
| T009 | Sign up and log in on the web app |
| T010 | The customer pages. The balance is still 0, because money only enters through a top-up |
| T018 | **All three operations** in the web app, under the default scenario (Pending → Approved) |
| T019 | The same, with every scenario of the bank simulator. Under "Webhook fails" the operation stays Pending |
| T022 | Lost webhooks and changes at the bank are fixed too |

## Settings the owner adds in Azure or Vercel

Each Azure one is added **before the merge** of its task. Without it, the app doesn't start after the deployment. The Vercel project is made **right after the merge** of T009, because Vercel needs the web app to be on `main`.

| Task | Setting |
|---|---|
| T006 | The admin's user name and password |
| T009 | The Vercel project, with the wallet's address ([the steps](../../../README.md#publish-the-web-app)) |
| T011 | The secret key for the bank's addresses: `Bank__ApiKey` |
| T012 | The webhook address and the webhook secret: `Bank__WebhookUrl` and `Bank__WebhookSecret` |
| T014 | The bank's address |

## Not in this plan

The SMS check of the phone number, which must be added before real use.
