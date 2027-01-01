# PRD-007: Accounts and Web App

- **Status:** Approved by the owner (2026-12-27)
- **Date:** 2026-12-27 (revised 2027-01-01)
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
| AU-08 | The phone number is an **Egyptian mobile number**: 11 digits starting with 010, 011, 012 or 015. The forms with +20 and 0020 are accepted too, and all are saved as `01XXXXXXXXX`. | Agreed |
| AU-09 | The national ID number is exactly **14 digits**. Nothing else about it is checked. | Agreed |
| AU-10 | A password has at least **8 characters**, and not only spaces. There is no other rule. After **5 wrong passwords** the account is locked for **15 minutes**. A session ends after **8 hours** without use. | Agreed |
| AU-11 | Sign-up doesn't log the customer in. The login page opens next. | Agreed |
| AU-12 | Branches and the admin log in on their **own staff login page**, with a branch code or the admin's user name, and a password. | Agreed |
| AU-13 | A **branch code** has 3 to 20 letters, digits or hyphens, with at least one letter, so it never looks like a phone number. | Agreed |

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
| Control the bank simulator (demo only, [PRD-005 §4](PRD-005-bank-simulator.md)) | No | No | Yes |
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
| WA-07 | The pages are in **English** only. | Agreed |
| WA-08 | After an operation, the branch gets a page with its live status. The page's address keeps working after a refresh. There is no list of the branch's operations. | Agreed |
| WA-09 | The customer's list shows their own top-ups, withdrawals and transfers, including received ones, newest first, 20 at a time. | Agreed |
| WA-10 | The admin has a view-only page with the transactions of all customers, newest first, 20 at a time, which can be filtered by **phone number** and **status**. Each row shows the time, type, amount, status, failure reason, the customer's phone number, the recipient's for a transfer, and the branch. | Agreed |

## 5. Acceptance criteria

| ID | Criterion |
|---|---|
| AC-AU-01 | A sign-up with a new phone number creates one account and one wallet with a balance of 0. |
| AC-AU-02 | A sign-up with a phone number that is already used is rejected; no second wallet is created. |
| AC-AU-03 | A wrong password doesn't log the customer in. |
| AC-AU-04 | A request without a login is refused on every endpoint except: sign-up, the two logins, the address that hands out the antiforgery token, the bank's webhook (which has its own signature check), the simulator's bank addresses (which need a secret key) and `/health`, which only says whether the app works. |
| AC-AU-05 | A customer can't see or use another customer's wallet or transactions. |
| AC-AU-06 | A customer can't call top-up or withdraw, and can't open the branch or admin area. |
| AC-AU-07 | A sign-up without a national ID number, or with one that is already used, is rejected. |
| AC-AU-08 | A disabled branch can't log in or make operations. |
| AC-AU-09 | An admin has no way to change a balance directly. |
| AC-AU-10 | `01012345678`, `+201012345678` and `00201012345678` are the same account. A number in any other format is rejected. |
| AC-AU-11 | A national ID that isn't exactly 14 digits, or a password shorter than 8 characters or of only spaces, is rejected. |
| AC-AU-12 | After 5 wrong passwords, the right password is refused too, until 15 minutes have passed. |
| AC-AU-13 | A branch or an admin can't log in on the customer login, and a customer can't log in on the staff login. |
| AC-AU-14 | A branch code with fewer than 3 or more than 20 characters, without a letter, or already used, is rejected. |
| AC-AU-15 | Only an admin can see the transactions of all customers, and can't change them. |
| AC-WA-01 | A P2P transfer shows Completed with the new balance. |
| AC-WA-02 | A customer with the page open sees a Pending operation change to Completed or Failed without refreshing. |
| AC-WA-03 | A branch that refreshes the page of an operation still sees its status. |
| AC-WA-04 | The customer's list shows received transfers, newest first, 20 at a time. |
| AC-WA-05 | The admin's list shows the transactions of all customers, newest first, 20 at a time. Filtered by a phone number, a status or both, it shows only what matches. |
