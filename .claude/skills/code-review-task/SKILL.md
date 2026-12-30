---
name: code-review-task
description: Use when an E-Wallet task such as T001 is implemented and its code needs a review before it is finalized, or when the owner asks to review a task's code.
argument-hint: "[T###]"
---

# Review a task's code

Task: $ARGUMENTS

Check that the code of one task is correct, follows our architecture, and follows the .NET and Next.js standards. This skill reports first. It changes code only after the owner says which findings to fix.

If no task number is given, list the tasks with status Implemented and ask which one. If the status is Planned or In progress, stop: it needs `/implement-task` first.

## 1. Collect

1. Read the task file and every PRD and TDR it links.
2. Find the task's changes: `git diff` against the main branch, plus uncommitted and new files. Without git, use the files named in the task and ask the owner if the list is complete.
3. Read the changed files in full, not only the changed lines, and the code that calls them.

## 2. Check

Go through every section of [review-checklist.md](review-checklist.md) that applies: correctness, architecture, .NET, Next.js, security, tests.

For a rule about .NET, EF Core, ASP.NET Core or Next.js that you aren't sure is current, check the docs with Context7 before reporting it.

Run the build and all the tests yourself. Don't rely on the results written in the task file.

## 3. Confirm each finding

Before reporting, read the code again and make sure the problem is real: name the input or situation that goes wrong, or the exact rule that is broken. Drop what you can't back up. Personal taste is not a finding.

## 4. Report

Write the findings in the **Review** section of the task file, and show them to the owner:

| # | Level | File and line | Problem | Rule or TDR | Fix |
|---|---|---|---|---|---|

- **Must fix:** wrong behavior, money or security problem, broken TDR or module boundary, missing or failing test.
- **Should fix:** breaks a coding standard or makes the code hard to maintain.
- **Optional:** a small improvement.

If there are none, say so plainly and list what was checked.

## 5. Fix

Ask the owner which findings to fix, and recommend all "Must fix" and "Should fix". If a fix needs a decision or a change to a PRD or TDR, ask with Option A / Option B and a recommendation.

After fixing: add a test for each wrong behavior, run the build and all the tests again, review the fixes themselves, and mark each finding **Fixed** or **Accepted by owner** in the table.

Set the task status to **Reviewed** only when no "Must fix" is left and all the tests pass. The next step is `/finalize-task T###`.
