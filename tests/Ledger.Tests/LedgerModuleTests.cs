using EWallet.ModuleTesting;

namespace EWallet.Ledger.Tests;

public sealed class LedgerModuleTests() : ModuleTests(
    "Ledger", "ledger", typeof(LedgerModule), (services, connectionString) => services.AddLedgerModule(connectionString));
