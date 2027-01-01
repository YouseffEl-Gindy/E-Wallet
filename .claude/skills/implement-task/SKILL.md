---
name: implement-task
description: Use when the owner asks to implement, build, start or continue a planned E-Wallet task such as T001.
argument-hint: "[T###]"
---

# Implement a planned task

Task: $ARGUMENTS

Build exactly what `docs/engineering/tasks/T###/task.md` says, with tests, and prove that it works.

If no task number is given, list the tasks that are Planned or In progress and ask which one. If the task file doesn't exist, stop: it needs `/plan-new-task` first.

**Ask every question with AskUserQuestion,** in every step below, never as text at the end of a reply. The owner often queues the next commands, and a reply that ends with a question lets the queue continue without the answer. The owner may see only the window, so explain the problem in the question itself. After the answer, continue the task in the same turn.

If the owner closes the window without answering, stop: don't choose for them, don't set the status to **Implemented**, and say which question is waiting.

## 1. Gate: earlier tasks Done, open questions 0

**Earlier tasks first.** Every task above this one in [the plan](../../../docs/engineering/tasks/README.md), and every task in its **Depends on**, must be **Done on GitHub's main branch**. The order is the order of the rows, not of the numbers. Run `git fetch origin`, then read each status with `git show origin/main:docs/engineering/tasks/T###/task.md`. The status in the working folder isn't enough: `/finalize-task` sets Done before the merge.

If one isn't Done there, stop before changing anything, and tell the owner which task it is, its status, and the command that continues it.

**Then the open questions.** Read the whole task file. Count the rows in its **Open questions** table yourself; don't trust the number at the top.

If there is even one:

1. Ask the owner about each one with AskUserQuestion: Option A, Option B, and one recommended with the reason.
2. Move each answer to the **Decisions** table, update the What / How / acceptance criteria it affects, and update the PRD or TDR if the owner approved a change to it.
3. Update the count.

**Write no code until the count is 0.** If the owner doesn't answer, stop there. A question that looks small, or has an obvious recommended answer, is still the owner's to answer.

## 2. Prepare

1. Read every PRD, TDR and architecture section linked in the task.
2. If the project is a git repository, work on a branch named `task/T###-short-title`. If there are uncommitted changes that don't belong to this task, ask the owner what to do with them.
3. If there is existing code, run all the tests now. If any already fail, show the owner which ones and ask what to do before changing anything.
4. Set the task status to **In progress**.

## 3. Build, test first

For each acceptance criterion:

1. Write a test for it and see it fail for the right reason.
2. Write the simplest code that makes it pass, following the TDRs.
3. Run the tests.

Put the criterion's ID in the test name or in a comment, so it can be found. Before using a library API, check its current docs with Context7.

**If something isn't decided** (the docs don't say, or the plan turns out to be wrong), stop that part and ask with Option A / Option B and a recommendation. Record the answer in **Decisions**. Build only what the task asks for.

## 4. What must be tested

| Changed in this task | Tests it needs |
|---|---|
| Business rule or logic | Unit tests: success, every rejection, and the limits (just inside and just outside) |
| Endpoint | Integration test through HTTP: success, invalid input, not logged in, wrong role, someone else's data |
| Database table, constraint or transaction | Integration test on real SQL Server: the constraint refuses bad data, and a failure in the middle saves nothing |
| Anything that moves or holds money | Ledger total is 0, available balance never goes below 0, and two requests at the same time can't spend the same money |
| Worker, webhook or reconciliation | Bank down, repeated message, lost webhook, last attempt used up |
| Page or component | Component test for what the user sees, including the error and Pending states |

Every row that applies to the task is required, even if no acceptance criterion mentions it.

## 5. Verify

1. Build the whole solution, with no new warnings.
2. Run **all** the tests of the project, not only the new ones, so anything broken elsewhere is found.
3. Go through the acceptance criteria one by one and find the passing test for each.
4. Start the app and try the main case for real, if the task has something that can be run.

Never delete, skip or weaken a test to make it pass. If an old test fails because the required behavior really changed, show the owner and ask first.

Fill in **Verification** in the task file: the commands you ran, their real results (passed / failed / skipped), and a table of acceptance criterion → test name.

Set the status to **Implemented** only if every criterion has a passing test and nothing fails. Otherwise leave it **In progress** and say exactly what is missing.

## 6. Report

Tell the owner, briefly: what was built, the test results, and anything that isn't verified. Don't commit or push; `/finalize-task` does that. The next step is `/code-review-task T###`.
