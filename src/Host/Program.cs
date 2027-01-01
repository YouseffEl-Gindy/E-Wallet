using EWallet.BankIntegration;
using EWallet.Host;
using EWallet.Identity;
using EWallet.Ledger;
using EWallet.Reconciliation;
using EWallet.Shared;
using EWallet.Transactions;
using EWallet.Wallets;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Wallet");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("The setting 'ConnectionStrings:Wallet' is missing. See README.md.");
}

builder.Services
    .AddIdentityModule(connectionString)
    .AddWalletsModule(connectionString)
    .AddLedgerModule(connectionString)
    .AddTransactionsModule(connectionString)
    .AddBankIntegrationModule(connectionString)
    .AddReconciliationModule(connectionString);

builder.Services.AddApiErrors();
builder.Services.AddHealthChecks().Add(new("database", new DatabaseHealthCheck(connectionString), null, null));

var app = builder.Build();

await app.Services.MigrateModuleDatabasesAsync();

app.UseApiErrors();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapIdentityEndpoints();

await app.RunAsync();
