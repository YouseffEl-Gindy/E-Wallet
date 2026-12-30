using EWallet.ModuleTesting;

namespace EWallet.Transactions.Tests;

public sealed class TransactionsModuleTests() : ModuleTests(
    "Transactions", "transactions", typeof(TransactionsModule), (services, connectionString) => services.AddTransactionsModule(connectionString));
