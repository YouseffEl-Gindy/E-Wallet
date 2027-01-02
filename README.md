# E-Wallet

A telecom-style mobile wallet on the customer's phone number. Customers put cash in and take cash out at company
branches, and send money to each other. The backend is a .NET 10 modular monolith with a double-entry ledger, a
transactional outbox and bank reconciliation.

**Status:** in progress. In the web app, a customer can sign up for a wallet, send money to another customer, and see the
balance and the list of transactions. Branches and the admin can log in, but their areas are still empty. Through the API, an
admin can add and disable branches, and choose how the simulated bank answers. The bank sends its late answers as signed
webhooks, but the wallet doesn't receive them yet. A branch can start a top-up and follow it. It stays Pending, because nothing
sends the request to the bank yet, so money can't enter a wallet yet.
This is a demo project: don't use it with real money or real personal data.

Start with the [documentation](docs/README.md): business rules, technical decisions, architecture and tasks.

## Run it

You need the .NET 10 SDK and SQL Server (the free Express edition is enough).

1. Tell the app where the database is. This is saved outside the repository, on your machine only:

   ```powershell
   dotnet user-secrets set "ConnectionStrings:Wallet" "Server=.\SQLEXPRESS;Database=EWallet;Trusted_Connection=True;TrustServerCertificate=True" --project src/Host
   ```

2. Choose the first admin's user name and a password of at least 8 characters. They are saved outside the repository too,
   and are only used while there is no admin yet. Changing them later doesn't change the admin:

   ```powershell
   dotnet user-secrets set "Admin:UserName" "<user name>" --project src/Host
   dotnet user-secrets set "Admin:Password" "<password>" --project src/Host
   ```

3. Make a secret key for the simulated bank, which runs inside the app. Any long random text works:

   ```powershell
   dotnet user-secrets set "Bank:ApiKey" ([guid]::NewGuid().ToString("N")) --project src/Host
   ```

4. Tell the simulated bank where to send its webhooks, and make the secret that signs them. The wallet doesn't have this
   address yet, so for now each webhook only leaves a warning in the log:

   ```powershell
   dotnet user-secrets set "Bank:WebhookUrl" "http://localhost:5000/api/bank/webhook" --project src/Host
   dotnet user-secrets set "Bank:WebhookSecret" ([guid]::NewGuid().ToString("N")) --project src/Host
   ```

5. Start it. The app creates the database, its tables and the admin by itself:

   ```powershell
   dotnet run --project src/Host
   ```

6. Open <http://localhost:5000/health>. It says `Healthy` when the database can be reached.

### The web app

You also need Node.js 24. Keep the wallet running, and open a second terminal in `src/WebApp`:

1. Install the packages, and make your own settings file. It holds the wallet's address, `http://localhost:5000`:

   ```powershell
   npm ci
   Copy-Item .env.example .env.local
   ```

2. Start it, and open <http://localhost:3000>:

   ```powershell
   npm run dev
   ```

## Test it

```powershell
dotnet test --solution EWallet.slnx
```

The integration tests use a real SQL Server. They create databases named `EWallet_Test_...` and delete them
afterwards. They use `.\SQLEXPRESS` with your Windows login. To use another server, set `EWALLET_TEST_SQLSERVER` to a
connection string without a database name.

The web app has its own checks. Run them in `src/WebApp`. The build also checks the types:

```powershell
npm run lint
npm test
npm run build
```

## Add a migration

Each module has its own migrations, and so has the bank simulator (`src/BankSimulator`). For example, for Ledger:

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project src/Modules/Ledger/Ledger --startup-project src/Host --context LedgerDbContext
```

Then change the new migration class from `public` to `internal`. A test fails if you forget.

## Publish the web app

The web app runs on [Vercel](https://vercel.com) (free plan). This is done once, after the web app is on `main`:

1. Log in to Vercel with GitHub, choose **Add New → Project**, and import `E-Wallet`.
2. Set **Root Directory** to `src/WebApp`. Vercel then recognizes Next.js by itself.
3. Under **Environment Variables**, add `WALLET_API_URL` with the wallet's `https://` address on Azure, without a slash at the
   end. It isn't a secret.
4. Choose **Deploy**, and open the address that Vercel shows.

After that, Vercel publishes every merge to `main`. It makes no previews for pull requests, because
[vercel.json](src/WebApp/vercel.json) turns them off ([TDR-019](docs/TDRs/TDR-019-web-app-hosting-and-tools.md)).

## How it is deployed

GitHub Actions ([ci-cd.yml](.github/workflows/ci-cd.yml)) builds and tests the wallet and the web app in every pull
request. After a merge to `main`, it tests again, stops the app, deploys to Azure App Service, starts the app, and checks `/health`. No password is stored in GitHub or Azure
([TDR-016](docs/TDRs/TDR-016-repository-ci-and-hosting.md)).

| Where | Name | Value |
|---|---|---|
| GitHub → Actions secrets | `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` | IDs of the deployment identity. They aren't passwords; they are kept here so the public logs don't show them |
| GitHub → Actions variables | `AZURE_WEBAPP_NAME`, `AZURE_WEBAPP_URL`, `AZURE_RESOURCE_GROUP` | The App Service name, its `https://` address, and its resource group |
| Azure → App Service → Environment variables | `ConnectionStrings__Wallet` | The database address, see below |
| Azure → App Service → Environment variables | `Admin__UserName`, `Admin__Password` | The first admin. Without them, an app that has no admin yet doesn't start. The password is a secret: only there, never in the repository |
| Azure → App Service → Environment variables | `Bank__ApiKey` | The secret key for the addresses of the simulated bank, a long random text. Without it, the app doesn't start. Only there, never in the repository |
| Azure → App Service → Environment variables | `Bank__WebhookUrl` | Where the simulated bank sends its webhooks: the app's own `https://` address, followed by `/api/bank/webhook`. Without it, the app doesn't start. It isn't a secret |
| Azure → App Service → Environment variables | `Bank__WebhookSecret` | The secret that signs the webhooks, another long random text. Without it, the app doesn't start. Only there, never in the repository |

The connection string has no password, because the app logs in with its managed identity:

```text
Server=tcp:<server-name>.database.windows.net,1433;Database=<database-name>;Authentication=Active Directory Default;Encrypt=True;Connect Timeout=60
```

The app's access to its database is granted once with [grant-app-access.sql](deploy/azure/grant-app-access.sql).
