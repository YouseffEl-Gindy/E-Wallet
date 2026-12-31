using System.Text.RegularExpressions;
using EWallet.ModuleTesting;

namespace EWallet.Shared.Tests;

/// <summary>TDR-004: money is a whole number everywhere, so the source code has no type or number with a fraction.</summary>
public sealed partial class NoFractionsTests
{
    [Fact(DisplayName = "T002-AC-02: no project uses float, double or decimal")]
    public void Source_code_has_no_fractions()
    {
        var source = Path.Combine(ModuleBoundary.FindRepositoryRoot(), "src");
        string[] files = [.. Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(source, file).Split(Path.DirectorySeparatorChar).Any(folder => folder is "bin" or "obj"))];

        Assert.NotEmpty(files);
        Assert.Empty(files.SelectMany(file => File.ReadLines(file).Where(HasFraction).Select(line => $"{file}: {line.Trim()}")));
    }

    [Theory(DisplayName = "T002-AC-02: a fraction in the code is found")]
    [InlineData("public decimal Amount { get; init; }")]
    [InlineData("double amount = 5;")]
    [InlineData("List<float> amounts = [];")]
    [InlineData("var amount = Convert.ToDecimal(text);")]
    [InlineData("System.Double amount = 5;")]
    [InlineData("var amount = 100.05;")]
    [InlineData("var amount = 100m;")]
    [InlineData("var fee = amount * .5;")]
    [InlineData("var amount = 1e3;")]
    [InlineData("var amount = 25E-1;")]
    [InlineData("Single amount = 5;")]
    [InlineData("System.Single amount = 5;")]
    [InlineData("Half amount = default;")]
    [InlineData("""column.HasColumnType("decimal(18,2)");""")]
    [InlineData("""column.HasColumnType("numeric(18,2)");""")]
    [InlineData("""column.HasColumnType("money");""")]
    [InlineData("""column.HasColumnType("real");""")]
    public void Fraction_is_found(string line)
    {
        Assert.True(HasFraction(line));
    }

    [Theory(DisplayName = "T002-AC-02: whole numbers, versions and comments are allowed")]
    [InlineData("public long AmountMinor { get; init; }")]
    [InlineData("var amount = 5_000_000;")]
    [InlineData("/// <summary>The double-entry ledger.</summary>")]
    [InlineData("""builder.HasAnnotation("ProductVersion", "10.0.16");""")]
    [InlineData("var first = items.Single();")]
    [InlineData("var first = items[..5];")]
    [InlineData("var number = 0x1e3;")]
    [InlineData("""throw new InvalidOperationException("The money can't move twice.");""")]
    public void Whole_number_is_allowed(string line)
    {
        Assert.False(HasFraction(line));
    }

    private static bool HasFraction(string line) =>
        !line.TrimStart().StartsWith("//", StringComparison.Ordinal)
        && (FractionType().IsMatch(line) || FractionColumn().IsMatch(line) || FractionNumber().IsMatch(Text().Replace(line, "")));

    // "Single" is also a LINQ method, so only a use as a type counts.
    [GeneratedRegex(@"\b(float|double|decimal|Half|Double|Decimal|ToDouble|ToDecimal|ToSingle|System\.Single)\b|(?<!\.)\bSingle\b(?!\()")]
    private static partial Regex FractionType();

    // SQL types that C# doesn't have. They are also normal words, so only a text that starts with one counts.
    [GeneratedRegex("\"(numeric|money|smallmoney|real)(\"|\\()")]
    private static partial Regex FractionColumn();

    // 100.05, 1e3 and 100m, or .5 without a number before the dot. A range such as [..5] is allowed.
    [GeneratedRegex(@"\b\d[\d_]*(\.\d|[eE][+-]?\d|[fFdDmM]\b)|(?<![\w.)\]])\.\d")]
    private static partial Regex FractionNumber();

    [GeneratedRegex("\"[^\"]*\"")]
    private static partial Regex Text();
}
