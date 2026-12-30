using EWallet.ModuleTesting;

namespace EWallet.Wallets.Tests;

public sealed class WalletsModuleTests() : ModuleTests(
    "Wallets", "wallets", typeof(WalletsModule), (services, connectionString) => services.AddWalletsModule(connectionString));
