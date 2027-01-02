# T010: Customer pages

- **Status:** Done
- **Open questions:** 0
- **Date:** 2026-12-31
- **Depends on:** [T008](../T008/task.md), [T009](../T009/task.md)
- **Docs:** [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md), [PRD-004](../../../PRDs/PRD-004-p2p-transfer.md), [PRD-001](../../../PRDs/PRD-001-e-wallet-overview.md), [TDR-014](../../../TDRs/TDR-014-web-app.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

The customer area works. The customer sees the balance, sends money, and follows their operations in a list. An operation that is Pending updates by itself.

**Not in this task:** top-up and withdraw, which only a branch can do (T018).

## Why

This is where a customer uses P2P and sees the result of what a branch did (WA-03, WA-04).

## How

1. Home: total, held and available balance, and the latest transactions, with a way to load the next 20.
2. Send money: the recipient's phone number and the amount. The page creates the idempotency key when the form opens (TDR-014), and a new one for every new transfer.
3. Transaction page: type, amount, status, the other person's phone number for a transfer, and the reason when it Failed.
4. While a transaction shown on the page is Pending, the page asks for its status every 3 seconds, then stops and refreshes the balance (TDR-014).

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T010-AC-01 | After a transfer, the page shows Completed and the new balance. | AC-WA-01 | UI |
| T010-AC-02 | A Pending operation changes to Completed or Failed on an open page without a refresh, and the page then stops asking. | AC-WA-02 | UI |
| T010-AC-03 | A double click on Send sends one request. When the answer is lost and the customer presses Send again, the same key is sent, and the customer sees one transfer. | TDR-014 | UI |
| T010-AC-04 | Not enough balance, an unknown recipient, the customer's own number, and an amount outside the limits each show their own message. | AC-P2P-02, AC-P2P-03, AC-P2P-04, AC-GEN-09 | UI |
| T010-AC-05 | An operation that Failed because the bank couldn't be reached says so and asks to try again. "Declined by the bank" and "technical error" have their own texts. | WA-05 | UI |
| T010-AC-06 | A received transfer is shown as money in, with the sender's phone number. | AC-WA-04 | UI |
| T010-AC-07 | While a withdrawal is Pending, the page shows the held amount and the lower available balance. | AC-GEN-03 | UI |
| T010-AC-08 | When the API can't be reached, the page says so and shows no wrong balance. | TDR-014 | UI |

## Doc changes

Made while planning (2026-12-31); see the [review log](../../../README.md#review-log). Building it changed the idempotency key in [TDR-014](../../../TDRs/TDR-014-web-app.md) and added the login that all tabs share, and it changed the same criterion in [T018](../T018/task.md).

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| How often does the page ask for the status? | Every 3 seconds | 2026-12-31 |
| The plan wanted a double click to send the same key twice, but the forms of T009 switch their button off after the first click. What does Send do? | The button goes off, so a double click sends one request. The same key protects a repeated Send after a lost answer | 2027-01-02 |

## Open questions

None.

## Verification

Run on 2027-01-02, on the developer's machine (Windows, Node.js 24.18, SQL Server Express).

| Command or check | Result |
|---|---|
| All tests before any change | .NET: 416 passed. Web: 85 passed. 0 failed, 0 skipped |
| The new tests before the code was written | All failed, as they should |
| `npm run lint` | No errors, no warnings |
| `npm test` | 118 passed, 0 failed, 0 skipped |
| `npm run build` (also checks the types) | Succeeded, no warnings |
| `dotnet build EWallet.slnx -c Release` and all its tests | 0 warnings. 416 passed, 0 failed, 0 skipped. No .NET code changed |
| Seven protections broken on purpose, one at a time | The tests failed each time, as they should: the same key for a repeated Send, no old balance while a new one is read, the new balance after a Pending operation, the 3 seconds, money in for a received transfer, the button that is off while sending, the message when the status can't be read |
| The built web app and the real wallet on a separate database, in a browser, also at phone size. The first money, the Pending withdrawal and its end came from SQL, because no API makes them yet | A Pending withdrawal showed 70.00 held and 930.00 of 1000.00 available. It changed to Completed on the open page without a refresh, the balance followed, and the page stopped asking. The list went from 20 to 25 rows. The own number and an amount above the balance were refused at their fields. A transfer of 100.05 showed Completed and the new balance, and the recipient saw it as money in. Someone else's transaction wasn't shown. The browser called only the web app's address |
| The answer to a transfer thrown away in the browser, then Send again | The wallet answered 200 and then 409 to the same key, and the page opened the first transfer. The database had one transfer, and the ledger total was 0 |
| The same with the wallet stopped | "The wallet can't be reached", and no balance |
| Test databases left after the runs | 0 |

| Criterion | Test (in `src/WebApp/src/app/customer`) | State |
|---|---|---|
| T010-AC-01 | `send/page.test.tsx` | Passed |
| T010-AC-02 | `transactions/[id]/page.test.tsx`, `page.test.tsx` | Passed |
| T010-AC-03 | `send/page.test.tsx` | Passed |
| T010-AC-04 | `send/page.test.tsx` | Passed |
| T010-AC-05 | `transactions/[id]/page.test.tsx` | Passed |
| T010-AC-06 | `page.test.tsx`, `transactions/[id]/page.test.tsx` | Passed |
| T010-AC-07 | `page.test.tsx` | Passed |
| T010-AC-08 | `page.test.tsx`, `transactions/[id]/page.test.tsx` | Passed |

Every test of a criterion has its ID in its name. Also tested: the next 20, also when they can't be loaded; a new key for every new transfer; an
empty list; a page that was closed stops asking; a session that ended; a transaction that doesn't exist.

**For the next pages (T017 to T019, T022, T024):**

- A form that moves money checks right before sending that the login is still the one that the page shows: `useLoginCheck` in
  `components/LoginCheck.ts`. T018 needs it too.
- `components/useAnswer.ts` reads an address of the wallet, and `components/Loading.tsx` shows that it waits or failed.
- `components/useLiveTransaction.ts` asks for the status every 3 seconds. It and `lib/transactionText.ts` are written for the customer: another
  login page, and "Try again at the branch". T018 needs its own of both.
- `post` in `lib/api.ts` takes extra headers, for the idempotency key. `sendMoney` in `lib/wallet.ts` shows what to do when the answer is lost.
- Give each page its own title, and remove the one of the area's layout. A title in a layout switches off the "| E-Wallet" of the pages below it.
- `testing/time.ts` stops the clock in a test. Let the page load with `pass(0)` before the time moves.

## Review

**Round 1, 2027-01-02:** all changed and new files, against the TDRs and the review checklist. The lint check, the build of the
web app and the .NET Release build gave 0 warnings. All 118 web tests (also in another time zone) and all 416 .NET tests passed.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Must fix | `components/useLiveTransaction.ts:52` | When the status of a Pending operation can't be read but the balance can, the page says nothing and shows "Pending" for as long as it lasts. Proven with a test: 10 failed questions in 30 seconds, and no message. | T010-AC-08; checklist, Next.js: error states are shown | Say at the operation that its status can't be read and that the page keeps trying | Fixed |
| 2 | Must fix | `components/TransactionDetails.tsx:15`, `components/CustomerHome.tsx:11` | The balance and the transactions are read at the same moment. If a withdrawal finishes just between the two answers, the page shows it as Completed next to the old balance with the held money, until the page is opened again. Rare, but proven with a test. | T010-AC-08: no wrong balance; TDR-014 | Read the balance after the transactions have answered | Fixed |
| 3 | Should fix | `components/Area.tsx:19`, `components/SendForm.tsx:31` | The area asks only once who is logged in. If another customer logs in in a second tab of the same browser, the first tab still shows the old phone number, but Send takes the money from the new customer's wallet. | TDR-013: the wallet comes from the login, so the page must show that login | Ask again who is logged in when the customer comes back to the tab, and start the area again if it is someone else | Fixed |
| 4 | Optional | `lib/api.ts:22` | An address with a cut-off transaction ID shows "Something went wrong. Try again.", and trying again never helps. | Checklist: errors say what is wrong | Show "There is no such transaction." there too | Fixed |
| 5 | Optional | `lib/transactionText.ts:32` | The comment says that the reason is undefined for other transactions, but it is null. | The code says something else | Correct the comment | Fixed |
| 6 | Should fix | `components/SendForm.tsx:31` | Round 2, a gap in the fix of 3: with a filled-in form in one window and a new login in another, a first click directly on Send starts the check and the transfer together. The money is then still taken from the wallet of the new customer. Proven with a test. | TDR-013, as in 3 | Right before sending, ask who is logged in. If it isn't the customer that the page shows, send nothing and start the area again | Fixed |

Checked, with nothing else to report: every criterion; no business rules in the pages; amounts without fractions; one API client; a new
antiforgery token for every change; the same key after a lost answer; the page stops asking when it is finished or closed; labels, keyboard
and focus; no `any`, no secret, no new package, and no known vulnerability in the packages. No .NET code changed.

**Round 2, 2027-01-02, after the fixes:** the owner chose to fix all five. A test for each wrong behavior failed before its fix. All 133 web
tests and all 416 .NET tests passed. In a browser with two tabs, the first one changed to the new customer when it got the focus. All of the
code was reviewed again, which gave number 6. The owner chose to fix it.

**Round 3, 2027-01-02, after that fix:** all 135 web tests and all 416 .NET tests passed, and the lint check and both builds gave 0 warnings. In
a browser, Send on a page that still showed the other customer sent nothing and started the page again, and a normal transfer
worked. All of the code was reviewed again. **No new findings.** The line numbers above are from before the fixes.
