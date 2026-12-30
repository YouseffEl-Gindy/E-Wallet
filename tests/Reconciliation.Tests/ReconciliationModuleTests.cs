using EWallet.ModuleTesting;

namespace EWallet.Reconciliation.Tests;

public sealed class ReconciliationModuleTests() : ModuleTests(
    "Reconciliation", "reconciliation", typeof(ReconciliationModule), (services, connectionString) => services.AddReconciliationModule(connectionString));
