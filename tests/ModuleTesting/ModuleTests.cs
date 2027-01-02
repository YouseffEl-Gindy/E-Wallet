using System.Xml.Linq;
using EWallet.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.ModuleTesting;

/// <summary>Rules that every module must follow. Each module's test project runs them for its own module.</summary>
public abstract class ModuleTests(string module, string schema, Type registration, Action<IServiceCollection, string> register)
{
    [Fact(DisplayName = "T001-AC-03: the module references only Contracts projects and Shared")]
    public void References_only_contracts_and_shared()
    {
        var folder = Path.Combine(ModuleBoundary.FindRepositoryRoot(), "src", "Modules", module);
        string[] projects = [Path.Combine(folder, module, $"{module}.csproj"), Path.Combine(folder, $"{module}.Contracts", $"{module}.Contracts.csproj")];

        Assert.All(projects, project =>
            Assert.Empty(ModuleBoundary.FindForbiddenReferences(Path.GetFileNameWithoutExtension(project), XDocument.Load(project))));
    }

    [Fact(DisplayName = "T001-AC-03: a reference to another module's implementation is found")]
    public void Reference_to_another_implementation_is_found()
    {
        var project = XDocument.Parse(@"<Project><ItemGroup>
            <ProjectReference Include=""..\..\Other\Other.Contracts\Other.Contracts.csproj"" />
            <ProjectReference Include=""..\..\Other\Other\Other.csproj"" />
            </ItemGroup></Project>");

        Assert.Equal(["Other"], ModuleBoundary.FindForbiddenReferences(module, project));
    }

    [Fact(DisplayName = "T011-AC-12: a module that references the bank simulator is found")]
    public void Reference_to_the_bank_simulator_is_found()
    {
        var project = XDocument.Parse(@"<Project><ItemGroup>
            <ProjectReference Include=""..\..\..\Shared\Shared.csproj"" />
            <ProjectReference Include=""..\..\..\BankSimulator\BankSimulator.csproj"" />
            </ItemGroup></Project>");

        Assert.Equal(["BankSimulator"], ModuleBoundary.FindForbiddenReferences(module, project));
        Assert.Equal(["Shared", "BankSimulator"], ModuleBoundary.FindForbiddenReferences($"{module}.Contracts", project));
    }

    [Fact(DisplayName = "TDR-003: a Contracts project that references Shared is found, because Shared brings EF Core with it")]
    public void Contracts_project_with_a_reference_to_shared_is_found()
    {
        var project = XDocument.Parse(@"<Project><ItemGroup>
            <ProjectReference Include=""..\..\Other\Other.Contracts\Other.Contracts.csproj"" />
            <ProjectReference Include=""..\..\..\Shared\Shared.csproj"" />
            </ItemGroup></Project>");

        Assert.Equal(["Shared"], ModuleBoundary.FindForbiddenReferences($"{module}.Contracts", project));
    }

    [Fact(DisplayName = "T001-AC-04: the only public type is the one that registers the module")]
    public void Only_the_registration_type_is_public()
    {
        Assert.Equal([registration], registration.Assembly.GetExportedTypes());
    }

    [Fact(DisplayName = "TDR-002: the module's DbContext uses the module's own schema")]
    public void DbContext_uses_the_modules_own_schema()
    {
        var services = new ServiceCollection();
        register(services, "Server=unused");
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var database = Assert.Single(provider.GetServices<ModuleDatabase>());
        var context = (DbContext)scope.ServiceProvider.GetRequiredService(database.ContextType);

        Assert.Equal(registration.Assembly, database.ContextType.Assembly);
        Assert.Equal(schema, context.Model.GetDefaultSchema());
    }
}
