using EWallet.BankIntegration;
using EWallet.BankSimulator;
using EWallet.Host;
using EWallet.Identity;
using EWallet.Identity.Contracts;
using EWallet.Ledger;
using EWallet.Reconciliation;
using EWallet.Shared;
using EWallet.Transactions;
using EWallet.Wallets;

var builder = WebApplication.CreateBuilder(args);

var connectionString = ReadSetting("ConnectionStrings:Wallet");
var bankKey = ReadSetting("Bank:ApiKey");

builder.Services
    .AddIdentityModule(connectionString)
    .AddWalletsModule(connectionString)
    .AddLedgerModule(connectionString)
    .AddTransactionsModule(connectionString)
    .AddBankIntegrationModule(connectionString)
    .AddReconciliationModule(connectionString);

// Not a module: it plays the external bank, and the wallet only reaches it by HTTP (TDR-017).
builder.Services.AddBankSimulator(connectionString, bankKey);

builder.Services.AddApiErrors();
builder.Services.AddApiAntiforgery();
builder.Services.AddHealthChecks().Add(new("database", new DatabaseHealthCheck(connectionString), null, null));

var app = builder.Build();

await app.Services.MigrateModuleDatabasesAsync();
await app.Services.MigrateBankSimulatorAsync();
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
endpoints.MapBankSimulatorEndpoints(adminRole: RoleNames.Admin);

await app.RunAsync();

string ReadSetting(string name) => builder.Configuration[name] is { } value && !string.IsNullOrWhiteSpace(value)
    ? value
    : throw new InvalidOperationException($"The setting '{name}' is missing. See README.md.");
