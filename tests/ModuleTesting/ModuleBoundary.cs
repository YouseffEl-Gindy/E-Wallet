using System.Xml.Linq;

namespace EWallet.ModuleTesting;

/// <summary>
/// TDR-003 rule 2: a module may reference Contracts projects and Shared, nothing else.
/// A Contracts project may reference only other Contracts projects, because Shared brings EF Core with it.
/// </summary>
internal static class ModuleBoundary
{
    public static IReadOnlyList<string> FindForbiddenReferences(string project, XDocument projectFile) =>
        [.. projectFile.Descendants("ProjectReference")
            .Select(reference => ProjectName(reference.Attribute("Include")!.Value))
            .Where(name => !IsContracts(name) && (name != "Shared" || IsContracts(project)))];

    public static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "EWallet.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("EWallet.slnx was not found above the test folder.");
    }

    private static bool IsContracts(string project) => project.EndsWith(".Contracts", StringComparison.Ordinal);

    // Project files use Windows separators, but the tests also run on Linux in CI.
    private static string ProjectName(string path) =>
        Path.GetFileNameWithoutExtension(path.Replace('\\', '/'));
}
