---
name: finalize-task
description: Use when a reviewed E-Wallet task such as T001 is ready to be shipped - final check, pull request, CI and merge on GitHub.
argument-hint: "[T###]"
disable-model-invocation: true
---

# Finalize a task

Task: $ARGUMENTS

Make sure the task is really ready, open a pull request with the GitHub CLI (`gh`), wait for the checks, and merge if GitHub allows it.

Only the owner can start this skill. Starting it is their permission to commit, push, open the PR and merge **this task's changes**, and nothing else.

If no task number is given, list the tasks with status Reviewed and ask which one.

**Ask every question with AskUserQuestion,** in every step below, never as text at the end of a reply. The owner often queues the next commands, and a reply that ends with a question lets the queue continue without the answer. The owner may see only the window, so explain the problem in the question itself. After the answer, continue in the same turn.

If the owner closes the window without answering, stop: don't choose for them, don't merge, and say which question is waiting.

## 1. Is it ready?

All of these must be true. If one isn't, stop and say which one and what fixes it.

- [ ] Status is **Reviewed** and open questions are 0
- [ ] Every "Must fix" and "Should fix" in the **Review** table is **Fixed** or **Accepted by owner**. Read the table yourself; don't rely on the status
- [ ] Every acceptance criterion has a test
- [ ] The whole solution builds, and **all** the tests pass, run again now (web app too: lint, tests, build)
- [ ] Docs match the code: PRDs, TDRs and architecture say what was really built

## 2. Is GitHub ready?

Check that the project is a git repository, `gh auth status` works, `git remote -v` shows our GitHub repo, and a CI workflow for pull requests exists (`.github/workflows/`).

If something is missing, stop and ask the owner. Don't create a repository, choose public or private, or add a CI workflow on your own.

## 3. Commit and push

1. Be on the task's branch, `task/T###-short-title`. Never commit to the main branch.
2. Look at `git status` and `git diff`. Stage only this task's files, by name. If other changes are there, ask about them.
3. Check the staged changes for passwords, keys, connection strings and `.env` files. If you find one, stop.
4. Set the task status to **Done**, so it arrives on main together with the code.
5. Commit with the message `T###: <what changed>`, and push the branch.
6. If main has moved, merge it into the branch and run all the tests again. If a conflict isn't obvious, ask.

## 4. Open the PR

If the branch already has an open PR, use it. Otherwise use `gh pr create`, with the title `T###: <title>` and a body with: What, Why, the acceptance criteria with their tests, the test results, and a link to the task file.

## 5. Wait for the checks

Run `gh pr checks <number> --watch --fail-fast` in the foreground, with a timeout of 10 minutes, and run it again if the checks are still pending. Not in the background: the reply could end before the merge, and the queue would start the next task too early.

| Result | What to do |
|---|---|
| All pass | Go to step 6 |
| One fails | Read the log with `gh run view <run-id> --log-failed` and find the real cause. Fix it on the branch if it's a problem in this task, run the tests, push, and wait again. After 2 failed fixes, or if the cause is outside this task, stop and ask |
| No checks reported | They can take a moment to appear, so look again for up to 2 minutes. Still none means nothing was checked: stop and tell the owner |

Pending, cancelled or missing checks are not passing checks. Never skip, disable or loosen a check to get a pass.

## 6. Merge, if allowed

Run `gh pr view <number> --json state,mergeable,mergeStateStatus,reviewDecision,headRefOid`.

Merge only if all the checks passed, `mergeable` is `MERGEABLE` and `mergeStateStatus` is `CLEAN`:

`gh pr merge <number> --squash --delete-branch --match-head-commit <headRefOid>`

This makes the task one commit on main and deletes the task's branch. Use another merge method only if the repo doesn't allow squash.

If GitHub doesn't allow the merge (a review is required, no permission, a conflict), leave the PR open and tell the owner what is needed. **Never use `--admin`**, force-push, or change the branch rules.

## 7. After the merge

1. Confirm that the PR state is `MERGED`, then switch to main and pull.
2. If a workflow runs on main (deployment), watch it with `gh run watch <run-id> --exit-status`, in the foreground too. If it fails, tell the owner right away; don't roll back without asking.
3. Update the project note in `~/brain/projects/e-wallet.md` with decisions and lessons learned.

Report: the PR link, the check results, merged or not, the deployment result, and anything left to do.
