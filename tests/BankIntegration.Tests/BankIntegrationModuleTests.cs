using EWallet.ModuleTesting;

namespace EWallet.BankIntegration.Tests;

public sealed class BankIntegrationModuleTests() : ModuleTests(
    "BankIntegration", "bank", typeof(BankIntegrationModule), (services, connectionString) => services.AddBankIntegrationModule(connectionString));
