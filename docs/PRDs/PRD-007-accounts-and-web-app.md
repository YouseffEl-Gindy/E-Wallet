# PRD-007: Accounts and Web App

- **Status:** Approved by the owner (2026-12-27)
- **Date:** 2026-12-27
- **Related:** [PRD-001](PRD-001-e-wallet-overview.md), [PRD-003](PRD-003-withdraw.md), [TDR-013](../TDRs/TDR-013-authentication-and-authorization.md), [TDR-014](../TDRs/TDR-014-web-app.md)

## 1. User stories

- As a customer, I sign up with my phone number in the app and get a wallet, without going to a branch. **(Agreed)**
- As a customer, I log in to see my balance, send money and follow my operations. **(Agreed)**
- As a branch employee, I use the same web app to do top-ups and withdrawals. **(Agreed)**
- As an admin, I use the same web app to do admin work. **(Agreed)**

## 2. Sign-up and login

| ID | Rule | Tag |
|---|---|---|
| AU-01 | A customer signs up and logs in with their **phone number**: a normal sign-up and login. | Agreed |
| AU-02 | The wallet is created **through the app**, not at a branch. | Agreed |
| AU-03 | The wallet is created automatically, in the same step as the sign-up, with a balance of 0. | Agreed |
| AU-04 | A phone number can be used by one account only, and so can a national ID number. | Agreed |
| AU-05 | The customer logs in with the phone number and a **password**. The first version doesn't check that the phone number really belongs to them (no SMS code). This check **must be added before real use**. | Agreed |
| AU-06 | The **national ID number** is **required at sign-up** and saved in the system, so the branch can compare it with the card when the customer withdraws. | Agreed |
| AU-07 | The national ID number is personal data: only the customer and branches can see it. | Agreed |

## 3. Who can do what

| Action | Customer | Branch | Admin |
|---|---|---|---|
| See balance and own transactions | Own wallet only | No | All transactions, view only |
| P2P transfer | From own wallet only | No | No |
| Top-up and withdraw | No (they go to a branch) | Yes | No |
| Look up a wallet's national ID number, to compare with the card | No | Yes | No |
| See the status of a top-up or withdrawal | Own | The ones it made | All |
| See discrepancies and corrections, and mark them as handled | No | No | Yes |
| Add and disable branches | No | No | Yes |
| Change a balance directly | No | No | **No** |

The admin column is **Agreed**. The customer and branch columns follow from what we agreed (**Derived**), and so does
"No" for the admin on the national ID number: it wasn't on the agreed list of admin abilities.

## 4. The web app

| ID | Rule | Tag |
|---|---|---|
| WA-01 | There is **one web app** for the whole e-wallet. It has a **customer** area, a **branch** area and an **admin** area. | Agreed |
| WA-02 | What a user sees depends on their role. | Derived |
| WA-03 | There are no notifications. The customer keeps the page open to see the result (BR-19). | Agreed |
| WA-04 | While an operation is Pending, the open page updates its status by itself, without a manual refresh. | Agreed |
| WA-05 | When an operation is Failed because the bank couldn't be reached, the page says so and asks to try again. | Agreed |
| WA-06 | In the branch area, the employee makes top-ups and withdrawals, sees the national ID number to compare it with the card, and sees when the operation is Completed or Failed. | Agreed |

## 5. Acceptance criteria

| ID | Criterion |
|---|---|
| AC-AU-01 | A sign-up with a new phone number creates one account and one wallet with a balance of 0. |
| AC-AU-02 | A sign-up with a phone number that is already used is rejected; no second wallet is created. |
| AC-AU-03 | A wrong password doesn't log the customer in. |
| AC-AU-04 | A request without a login (or branch credential) is refused on every endpoint except sign-up, login, the bank's webhook (which has its own signature check) and `/health`, which only says whether the app works. |
| AC-AU-05 | A customer can't see or use another customer's wallet or transactions. |
| AC-AU-06 | A customer can't call top-up or withdraw, and can't open the branch or admin area. |
| AC-AU-07 | A sign-up without a national ID number, or with one that is already used, is rejected. |
| AC-AU-08 | A disabled branch can't log in or make operations. |
| AC-AU-09 | An admin has no way to change a balance directly. |
| AC-WA-01 | A P2P transfer shows Completed with the new balance. |
| AC-WA-02 | A customer with the page open sees a Pending operation change to Completed or Failed without refreshing. |
