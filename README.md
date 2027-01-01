# E-Wallet

A telecom-style mobile wallet on the customer's phone number. Customers put cash in and take cash out at company
branches, and send money to each other. The backend is a .NET 10 modular monolith with a double-entry ledger, a
transactional outbox and bank reconciliation.

**Status:** in progress. A customer can sign up through the API, gets a wallet, and can log in; money can't be moved yet.
This is a demo project: don't use it with real money or real personal data.

Start with the [documentation](docs/README.md): business rules, technical decisions, architecture and tasks.

## Run it

You need the .NET 10 SDK and SQL Server (the free Express edition is enough).

1. Tell the app where the database is. This is saved outside the repository, on your machine only:

   ```powershell
   dotnet user-secrets set "ConnectionStrings:Wallet" "Server=.\SQLEXPRESS;Database=EWallet;Trusted_Connection=True;TrustServerCertificate=True" --project src/Host
   ```

2. Start it. The app creates the database and its tables by itself:

   ```powershell
   dotnet run --project src/Host
   ```

3. Open <http://localhost:5000/health>. It says `Healthy` when the database can be reached.

## Test it

```powershell
dotnet test --solution EWallet.slnx
```

The integration tests use a real SQL Server. They create databases named `EWallet_Test_...` and delete them
afterwards. They use `.\SQLEXPRESS` with your Windows login. To use another server, set `EWALLET_TEST_SQLSERVER` to a
connection string without a database name.

## Add a migration

Each module has its own migrations. For example, for Ledger:

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project src/Modules/Ledger/Ledger --startup-project src/Host --context LedgerDbContext
```

Then change the new migration class from `public` to `internal`. A test fails if you forget.

## How it is deployed

GitHub Actions ([ci-cd.yml](.github/workflows/ci-cd.yml)) builds and tests every pull request. After a merge to
`main`, it tests again, stops the app, deploys to Azure App Service, starts the app, and checks `/health`. No password is stored in GitHub or Azure
([TDR-016](docs/TDRs/TDR-016-repository-ci-and-hosting.md)).

| Where | Name | Value |
|---|---|---|
| GitHub → Actions secrets | `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` | IDs of the deployment identity. They aren't passwords; they are kept here so the public logs don't show them |
| GitHub → Actions variables | `AZURE_WEBAPP_NAME`, `AZURE_WEBAPP_URL`, `AZURE_RESOURCE_GROUP` | The App Service name, its `https://` address, and its resource group |
| Azure → App Service → Environment variables | `ConnectionStrings__Wallet` | The database address, see below |

The connection string has no password, because the app logs in with its managed identity:

```text
Server=tcp:<server-name>.database.windows.net,1433;Database=<database-name>;Authentication=Active Directory Default;Encrypt=True;Connect Timeout=60
```

The app's access to its database is granted once with [grant-app-access.sql](deploy/azure/grant-app-access.sql).
