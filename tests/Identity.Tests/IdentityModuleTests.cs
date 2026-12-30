using EWallet.ModuleTesting;

namespace EWallet.Identity.Tests;

public sealed class IdentityModuleTests() : ModuleTests(
    "Identity", "identity", typeof(IdentityModule), (services, connectionString) => services.AddIdentityModule(connectionString));
