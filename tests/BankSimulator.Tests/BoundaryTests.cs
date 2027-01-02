using System.Xml.Linq;
using EWallet.ModuleTesting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.BankSimulator.Tests;

public sealed class BoundaryTests
{
    [Fact(DisplayName = "T011-AC-12: the bank simulator references no project of the wallet, because it stands for an external bank")]
    public void References_no_project()
    {
        var project = XDocument.Load(Path.Combine(ModuleBoundary.FindRepositoryRoot(), "src", "BankSimulator", "BankSimulator.csproj"));

        Assert.Empty(ModuleBoundary.FindReferences(project));
    }

    [Fact(DisplayName = "T011-AC-12: a reference of the simulator to a module is found, also to its Contracts")]
    public void Reference_to_a_module_is_found()
    {
        var project = XDocument.Parse(@"<Project><ItemGroup>
            <ProjectReference Include=""..\Modules\Ledger\Ledger\Ledger.csproj"" />
            <ProjectReference Include=""..\Modules\Identity\Identity.Contracts\Identity.Contracts.csproj"" />
            </ItemGroup></Project>");

        Assert.Equal(["Ledger", "Identity.Contracts"], ModuleBoundary.FindReferences(project));
    }

    [Fact(DisplayName = "TDR-003: the only public type is the one that connects the simulator to the app")]
    public void Only_the_setup_is_public()
    {
        Assert.Equal([typeof(BankSimulatorSetup)], typeof(BankSimulatorSetup).Assembly.GetExportedTypes());
    }

    [Fact(DisplayName = "TDR-017: the bank's records are in the schema bank_simulator")]
    public void Uses_its_own_schema()
    {
        using var provider = new ServiceCollection().AddBankSimulator("Server=unused", "key", new("http://unused"), "secret").BuildServiceProvider();
        using var scope = provider.CreateScope();

        var model = scope.ServiceProvider.GetRequiredService<BankSimulatorDbContext>().Model;

        Assert.All(model.GetEntityTypes(), type => Assert.Equal("bank_simulator", type.GetSchema()));
    }
}
