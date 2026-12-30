---
name: plan-new-task
description: Use when the owner asks to plan, define or add a new task, feature or change in the E-Wallet project, before any code is written for it.
argument-hint: "[what the task should do]"
---

# Plan a new task

Request: $ARGUMENTS

Turn the request into a written task at `docs/engineering/tasks/T###/task.md`. This skill writes documents only, never code.

**Core rule: no assumptions.** Everything in the task comes from the docs or from an answer the owner gave. Anything else is a question.

If the request is empty, ask the owner what the task should do, and stop.

## 1. Read the docs

1. Read `docs/README.md`, `docs/engineering/architecture.md`, `docs/PRDs/README.md` and `docs/TDRs/README.md`.
2. Read in full every PRD and TDR that touches the request. Follow their links to related records.
3. Read the existing tasks in `docs/engineering/tasks/` that overlap with the request or that it depends on.
4. If there is code, read the parts the task will touch.

## 2. Find the gaps

Compare the request with the docs and list:

- **Missing:** something the task needs that no PRD or TDR decides (a rule, a limit, a library, an error case).
- **Conflict:** the request says one thing and a PRD or TDR says another.
- **Doc change:** a new TDR, or a change to a PRD, TDR or the architecture file, that the task needs.
- **Too big:** the request is several independent pieces. Splitting it is also a question for the owner.

## 3. Ask the owner

Ask about every item from step 2 with AskUserQuestion, before writing anything that depends on it. Each question has:

- the problem in one or two plain sentences, with the PRD or TDR it touches
- **Option A** and **Option B** (more only if they are really different), each with what it means in practice
- **one recommended option**, listed first and marked "(Recommended)", with the reason

A doc change is asked the same way: say which file, what it says now, and what it would say.

If an answer raises a new question, ask that too. If the owner doesn't answer or postpones a question, it stays in the task as an open question. Never pick an answer for them.

## 4. Update PRDs and TDRs (only what was approved)

- **PRD change:** edit the rule and its acceptance criteria, tag it **Agreed**.
- **New TDR:** use the next free number and the template in `docs/TDRs/README.md`, status **Accepted**, and add it to the index.
- **Changed TDR decision:** write a new TDR and mark the old one "Superseded by TDR-0XX". For a small detail, edit it in place.
- Update `architecture.md` if modules, flows or containers change.
- Add a line to the review log in `docs/README.md`.

## 5. Write the task

1. Number: the highest existing `T###` folder plus one, starting at `T001`. Numbers are never reused.
2. Copy the structure of [task-template.md](task-template.md) into `docs/engineering/tasks/T###/task.md`. Keep every section. Write "None" where there is nothing.
3. Each acceptance criterion can be checked by a test, and points to the PRD criterion it covers if there is one. Cover success, rejection and failure cases.
4. Set the open question count to the real number of unanswered questions.

## 6. Check and report

Read the task once as if you had never seen this conversation. Any sentence that isn't backed by a doc or an owner's answer becomes an open question.

Tell the owner, briefly: the task number and link, what it will do, which PRDs/TDRs changed, and the open questions left. The next step is `/implement-task T###`.
