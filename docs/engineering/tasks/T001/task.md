# T001: Project setup

- **Status:** Done
- **Open questions:** 0
- **Date:** 2026-12-27
- **Depends on:** None
- **Docs:** [TDR-001](../../../TDRs/TDR-001-dotnet-backend.md), [TDR-002](../../../TDRs/TDR-002-sql-server.md), [TDR-003](../../../TDRs/TDR-003-modular-monolith.md), [TDR-012](../../../TDRs/TDR-012-data-access-ef-core.md), [TDR-015](../../../TDRs/TDR-015-testing-tools.md), [TDR-016](../../../TDRs/TDR-016-repository-ci-and-hosting.md), [architecture §4 and §5](../../architecture.md), [PRD-007 AC-AU-04](../../../PRDs/PRD-007-accounts-and-web-app.md)

<!-- Status goes: Planned → In progress → Implemented → Reviewed → Done -->

## What

An empty but working e-wallet backend:

- the .NET solution with the Host, `Shared` and the six modules, each with its own database schema
- a connection to SQL Server, checked by a `/health` address
- test projects that run with one command
- a public GitHub repository, where every pull request is built and tested
- automatic deployment to Azure after every merge

**Not in this task:**

- any business feature: no sign-up, wallets, ledger or operations, and no business tables
- the bank simulator and the web app; each is created in its own later task
- the unit of work and the `Money` type in `Shared`; the first task that needs them adds them
- a domain name, and any paid hosting

## Why

Every later task needs a place to put code, a way to prove that it works, and a safe way to reach `main`. `/finalize-task` can't run without git, GitHub and CI. This task serves no business rule by itself. It puts in place the module boundaries of TDR-003 while they are still easy to check.

## How

### A. Before coding (owner)

1. Install the **.NET 10 SDK**, next to the .NET 11 SDK that is already there.

### B. Git and the first commit

2. `git init` with the branch `main`, and set the GitHub noreply email for this repository only.
3. Add a `.gitignore` for .NET, Node and secrets files.
4. Create the public repository `YouseffEl-Gindy/E-Wallet` with `gh`, and push one commit with only `docs/`, `.claude/skills/` and `.gitignore`. Check these files for secrets and personal data before the push, because the repository is public.
5. Create the branch `task/T001-project-setup`. Everything below happens there.

### C. The solution (TDR-001, TDR-003)

6. `global.json` that fixes the .NET 10 SDK. Settings shared by all projects: `net10.0`, nullable reference types on, warnings treated as errors.
7. The projects under `src/`, with the layout of TDR-003: `Host`, `Shared`, and for each of Identity, Wallets, Transactions, Ledger, BankIntegration and Reconciliation a `.Contracts` project and an implementation project.
8. Each module has one public method that registers it in the Host. Everything else in the implementation is `internal`.
9. Project references follow architecture §5.1: a module references only the Contracts it uses, and the Host references the modules.

### D. The database (TDR-002, TDR-012)

10. Each module has its own DbContext with its own schema: `identity`, `wallets`, `transactions`, `ledger`, `bank`, `reconciliation`.
11. Each module has a first migration that only creates its schema, with its migrations history table in that same schema.
12. The Host applies all the migrations when it starts. If a migration fails, the app stops with a clear error and doesn't start half-ready.
13. The connection string comes from configuration. It is never in a file that git tracks. If it is missing, the app refuses to start and says which setting is missing.
14. `GET /health` answers without a login: `Healthy` (200) when the database can be reached, `Unhealthy` (503) when it can't, with no other details. It is the only address in this task.

### E. Tests (TDR-015)

15. One xUnit v3 test project per module, and one for integration tests that starts the Host on a real SQL Server test database and deletes that database afterwards.
16. A test that reads the project references and fails if a module references another module's implementation.

### F. CI (TDR-016)

17. A GitHub Actions workflow for pull requests and `main`: install the SDK from `global.json`, build, start a SQL Server 2025 container (the same version as the local one), and run all the tests. The container's password is made up fresh in every run.
18. Protect `main`: changes only through a pull request, and CI must pass.

### G. Azure and CD (TDR-016)

19. The **owner** creates these in Azure, with step-by-step help: an App Service on the Free plan (F1), a database on the free offer, a managed identity for the app, and the trust between Azure and this repository (OpenID Connect). The names and the region are chosen then. The app name must be unique in all of Azure.
20. The owner runs a small SQL script once, which gives the app's identity access to the database. The script is in the repository and has no secrets.
21. A workflow that runs after CI has passed on `main`: publish the Host, deploy it, then ask `/health` until it answers `Healthy`. It fails if that takes too long. The waiting time allows for the app and the database to wake up.

### H. Documentation

22. A `README.md` at the root: what the project is, how to run it, how to run the tests, and how it is deployed.

Steps 19 and 20 must be finished before `/finalize-task T001`, because the first merge starts the first deployment.

## Acceptance criteria

| ID | Criterion | From | Test type |
|---|---|---|---|
| T001-AC-01 | The whole solution builds with the .NET 10 SDK, with no warnings. | TDR-001 | CI |
| T001-AC-02 | One `dotnet test` command runs all the test projects, and each project has at least one real test. | TDR-015 | CI |
| T001-AC-03 | No module references another module's implementation project. Adding such a reference makes a test fail. | TDR-003 | Unit |
| T001-AC-04 | In each module's implementation project, the only public type is the one that registers the module. | TDR-003 | Unit |
| T001-AC-05 | When the app starts with an empty database, the six schemas exist, each with its own migrations history table. | TDR-002, TDR-012 | Integration |
| T001-AC-06 | Starting the app a second time on the same database works and changes nothing. | TDR-012 | Integration |
| T001-AC-07 | `/health` answers 200 `Healthy` without a login when the database can be reached. | AC-AU-04 | Integration |
| T001-AC-08 | `/health` answers 503 `Unhealthy` when the database can't be reached, and the answer has no server name, database name or error text. | AC-AU-04 | Integration |
| T001-AC-09 | Without a connection string the app doesn't start, and the error names the missing setting. | TDR-001 | Integration |
| T001-AC-10 | The integration tests leave no test database behind, and never touch the development database. | TDR-015 | Integration |
| T001-AC-11 | The repository has no secret in any commit, and commits show the noreply email. | TDR-001, TDR-016 | Check before each push |
| T001-AC-12 | A pull request with a failing test can't be merged into `main`. | TDR-016 | Check on GitHub |
| T001-AC-13 | After the merge, the app is deployed without anyone doing anything, and `/health` at its Azure address answers `Healthy`. | TDR-016 | Check after merge |
| T001-AC-14 | No Azure or database password is stored in GitHub or in the app's settings. | TDR-016 | Check on GitHub and Azure |

T001-AC-13 can only be checked after the merge, so `/finalize-task` checks it. All the others are checked before.

## Doc changes

- New: [TDR-015](../../../TDRs/TDR-015-testing-tools.md) (testing tools) and [TDR-016](../../../TDRs/TDR-016-repository-ci-and-hosting.md) (repository, CI/CD, hosting)
- [TDR-001](../../../TDRs/TDR-001-dotnet-backend.md): the SDK version is fixed with `global.json`
- [TDR-012](../../../TDRs/TDR-012-data-access-ef-core.md): migrations run when the app starts
- [PRD-007](../../../PRDs/PRD-007-accounts-and-web-app.md) AC-AU-04: `/health` needs no login
- [architecture.md](../../architecture.md): a new part about deployment

## Decisions

| Question | Owner's answer | Date |
|---|---|---|
| Public or private repository? | Public | 2026-12-27 |
| How much does T001 create? | The wallet backend only. The bank simulator and the web app come later | 2026-12-27 |
| Which .NET SDK? | Stay on .NET 10 and install its SDK | 2026-12-27 |
| CI only, or CI and CD? | CI and CD now | 2026-12-27 |
| Where is it hosted? | Azure free, as a demo. DigitalOcean was considered, but it has no free plan that can run this app | 2026-12-27 |
| How does GitHub get permission to deploy? | OpenID Connect | 2026-12-27 |
| How does the deployed app log in to the database? | Managed identity | 2026-12-27 |
| How are migrations applied? | Automatically when the app starts | 2026-12-27 |
| Which test framework? | xUnit v3 | 2026-12-27 |
| Which database do the integration tests use? | Real SQL Server everywhere | 2026-12-27 |
| A domain name? | Not yet | 2026-12-27 |
| Which commit email? | GitHub private (noreply) email | 2026-12-27 |
| May the first commit go directly to `main`? | Yes, with the docs and skills only | 2026-12-27 |
| May `/health` work without a login? | Yes | 2026-12-27 |

## Open questions

None.

## Verification

Run on 2026-12-30, on the developer's machine (Windows, .NET SDK 10.0.405, SQL Server 2025 Express).

| Command or check | Result |
|---|---|
| `dotnet build EWallet.slnx -c Release` | Succeeded, 0 warnings |
| `dotnet test --solution EWallet.slnx` | 38 passed, 0 failed, 0 skipped (12 seconds), after the review fixes |
| `dotnet publish src/Host -c Release` | Succeeded |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages |
| `dotnet run --project src/Host`, following the README | Created the database with six schemas; `/health` answered 200 `Healthy` |
| Two module rules broken on purpose, in a temporary copy | The AC-03 and AC-04 tests failed, as they should |
| Test databases left after the runs | 0 |

| Criterion | Proof | State |
|---|---|---|
| T001-AC-01 | Release build | Passed, also in CI on `main` (2026-12-30 and 2026-12-31) |
| T001-AC-02 | `dotnet test`: 7 test projects, each with tests | Passed, also in CI on `main` (2026-12-30 and 2026-12-31) |
| T001-AC-03 | `ModuleTests.References_only_contracts_and_shared`, `ModuleTests.Reference_to_another_implementation_is_found`, `ModuleTests.Contracts_project_with_a_reference_to_shared_is_found` (each module) | Passed |
| T001-AC-04 | `ModuleTests.Only_the_registration_type_is_public` (each module) | Passed |
| T001-AC-05 | `StartupTests.Startup_creates_every_module_schema` | Passed |
| T001-AC-06 | `StartupTests.Second_startup_changes_nothing` | Passed |
| T001-AC-07 | `HealthTests.Healthy_when_the_database_answers` | Passed |
| T001-AC-08 | `HealthTests.Unhealthy_without_details_when_the_database_is_gone`, `HealthTimeoutTests.Gives_up_when_the_server_never_answers` | Passed |
| T001-AC-09 | `StartupFailureTests.Missing_connection_string_stops_startup` | Passed |
| T001-AC-10 | `TestDatabaseTests.Test_database_is_deleted` | Passed |
| T001-AC-11 | Files scanned before the first push; commit uses the noreply email | Passed for the first commit; repeat before the next push |
| T001-AC-12 | `main` requires "Build and test" and a pull request, for admins too | Passed: in pull request 2 (2026-12-30) "Build and test" failed and GitHub blocked the merge |
| T001-AC-13 | Deploy job and `/health` check in `ci-cd.yml` | Passed: the deploy job succeeded after both merges to `main`; `/health` answered `Healthy` on 2026-12-31 |
| T001-AC-14 | OpenID Connect and managed identity; GitHub holds three IDs and no password, and the app's connection string has no password | Passed: checked on 2026-12-31 in GitHub and in the app's settings on Azure; the deployments work without a password |

Also tested: a failed migration stops the app (`StartupFailureTests.Failed_migration_stops_startup`).

The owner finished the Azure steps (How 19 and 20) on 2026-12-30.

**Only GitHub can prove these, so `/finalize-task` must check them:** CI passes there (AC-01, AC-02), a pull request
with a failing test can't be merged (AC-12), and the first deployment answers `Healthy` (AC-13, AC-14).
All of them were checked after the merge. The proof of AC-12, AC-13 and AC-14 was recorded with T002.

## Review

Reviewed on 2026-12-30: all new files, against the TDRs and the review checklist. A clean Release build gave 0
warnings, and all 31 tests passed again. **No "Must fix" findings.** The owner asked to fix 1 to 5 and accept 6.
Line numbers are from before the fixes.

| # | Level | File and line | Problem | Rule or TDR | Fix | State |
|---|---|---|---|---|---|---|
| 1 | Should fix | `.github/workflows/ci-cd.yml:93` | After a deployment, the check asks `/health` until it hears `Healthy`, but the **old** version may still be running and answer first. A broken new version could then look like a success. It can't happen in the very first deployment, but it can in every later one. | T001-AC-13 | Stop the app, deploy, start it, then check. Only the new version can answer. The demo is offline for a short time | Fixed |
| 2 | Optional | `src/Host/Program.cs:26`, `src/Host/DatabaseHealthCheck.cs:20` | The health check has no time limit of its own. If the server can't be reached at all, it waits for the connection timeout, which is 60 seconds on Azure. | T001-AC-08 | Limit it to 10 seconds, with a test for a server that doesn't answer | Fixed |
| 3 | Optional | `src/Host/DatabaseHealthCheck.cs:18-29` | The `try` / `catch` isn't needed: ASP.NET Core already turns any exception in a health check into `Unhealthy` and logs it. | Simplicity | Remove it. The AC-08 test already covers the behavior | Fixed |
| 4 | Optional | `tests/ModuleTesting/ModuleBoundary.cs:11` | The boundary test lets a Contracts project reference `Shared`, which brings EF Core with it. No project does this now, but the test wouldn't notice. | TDR-003, checklist "Abstraction leakage" | Contracts projects may reference only other Contracts projects | Fixed |
| 5 | Optional | `README.md`, "How it is deployed" | The exact shape of the Azure connection string isn't written anywhere, so the setting couldn't be recreated from the docs. | Docs match the setup | Add it with placeholders. It has no password | Fixed |
| 6 | Optional | `src/Host/Program.cs:32` | Anyone can call `/health`, and each call wakes the database. Someone who calls it all day could use up the free database hours of the month. It costs no money: the database pauses. | TDR-016, known limits | Accept it for the demo. Look at it again before real use | Accepted by owner |

Checked, with nothing to report: module references and `internal` types, one schema and history table per module,
secrets in files, `https`, permissions of the CI jobs, fixed versions of GitHub Actions, vulnerable packages, names,
async code, and leftover test databases. The ledger, money and web app parts of the checklist don't apply to this task.

**After the fixes:** 0 warnings, 38 tests passed. The tests for findings 2 and 4 failed before the fix and pass now. The
fix for finding 1 is a change to the deployment itself, so only a real deployment on GitHub can prove it.
