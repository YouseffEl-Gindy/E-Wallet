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
builder.Services.AddApiAntiforgery();
builder.Services.AddHealthChecks().Add(new("database", new DatabaseHealthCheck(connectionString), null, null));

var app = builder.Build();

await app.Services.MigrateModuleDatabasesAsync();
await app.Services.CreateFirstAdminAsync();

app.UseApiErrors();
app.UseAuthentication();
app.UseAuthorization();
app.UseApiAntiforgery();

// Every endpoint goes in this group, so it needs a login unless it says AllowAnonymous itself (PRD-007 AC-AU-04).
var endpoints = app.MapGroup("").RequireAuthorization().DisableCookieRedirect();
endpoints.MapHealthChecks("/health").AllowAnonymous();
endpoints.MapApiAntiforgery();
endpoints.MapIdentityEndpoints();
endpoints.MapWalletsEndpoints();
endpoints.MapTransactionsEndpoints();

await app.RunAsync();
