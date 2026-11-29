using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CodoMetis.TypeKit.Conventions.Tests;

/// <summary>
/// Every context of the EF Core tests begins its options in <c>TestOptions</c>, which is where the suite answers
/// EF's warning about more than twenty internal service providers.
/// </summary>
/// <remarks>
/// EF raises that warning as an error for the first configuration built after the twentieth, and which one that is
/// follows the order the test classes run in. A context that begins its options on its own passes on every machine
/// until an order puts it there: ten cases of the column facets on Linux and <c>net11.0</c> alone (issue 290), after
/// two earlier contexts had each been given the rule for itself. A builder that copies options already made
/// (<c>new DbContextOptionsBuilder&lt;T&gt;(options)</c>) carries the rule with them and is allowed.
/// </remarks>
public sealed class EfCoreTestOptionsTests
{
    private const string Home = "TestOptions.cs";

    [Fact]
    public void A_builder_begun_past_the_one_place_is_found()
    {
        const string source =
            """
            class C
            {
                object A() => new DbContextOptionsBuilder<Db>().UseSqlite(connection).Options;
                object B() => new DbContextOptionsBuilder().UseSqlite(connection).Options;
                object C() => new DbContextOptionsBuilder<Outer.Db<int, string>>().Options;
                object D() => new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<Db>().Options;
                object E() => new DbContextOptionsBuilder<Db>(options).UseModel(model).Options;
                object F() => TestOptions.For<Db>().UseSqlite(connection).Options;
                object G() => new DbContextOptionsBuilderFactory().Create();
            }
            """;

        BuildersBegun(source, Path.Combine(Repository.Root, "C.cs")).ShouldBe(["C.cs:3", "C.cs:4", "C.cs:5", "C.cs:6"]);
    }

    [Fact]
    public void The_one_place_begins_the_builders()
    {
        // The positive control: the walker finds the two builders the one place itself begins, so an empty result
        // below cannot mean it stopped finding anything, or that the project moved.
        var home = Sources().Single(path => Path.GetFileName(path) == Home);

        BuildersBegun(File.ReadAllText(home), home).Count.ShouldBe(2);
        Sources().Count.ShouldBeGreaterThanOrEqualTo(20);
    }

    [Fact]
    public void No_context_of_the_EF_Core_tests_begins_its_options_past_the_one_place()
    {
        var offending = Sources().Where(path => Path.GetFileName(path) != Home)
                                 .SelectMany(path => BuildersBegun(File.ReadAllText(path), path))
                                 .ToArray();

        offending.ShouldBeEmpty(
            "A context whose options begin with 'new DbContextOptionsBuilder' fails by test order, once it is the first " +
            "configuration built after EF's twentieth service provider. Begin them with TestOptions.For<TContext>():" +
            $"{Environment.NewLine}{string.Join(Environment.NewLine, offending)}");
    }

    private static IReadOnlyList<string> Sources()
    {
        var project = Path.Combine(Repository.Root, "test", "CodoMetis.TypeKit.EntityFrameworkCore.Tests");

        return
        [
            .. Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories)
                        .Where(path => !Path.GetRelativePath(project, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
                        .Order(StringComparer.Ordinal)
        ];
    }

    /// <summary>Each <c>new DbContextOptionsBuilder</c>, generic or not, that is given no options to copy.</summary>
    private static IReadOnlyList<string> BuildersBegun(string source, string path)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var tree              = CSharpSyntaxTree.ParseText(source, path: path, cancellationToken: cancellationToken);
        var lines             = tree.GetText(cancellationToken).Lines;

        return
        [
            .. tree.GetRoot(cancellationToken)
                   .DescendantNodes()
                   .OfType<ObjectCreationExpressionSyntax>()
                   .Where(creation => SimpleName(creation.Type) == "DbContextOptionsBuilder" && creation.ArgumentList is not { Arguments.Count: > 0 })
                   .Select(creation => $"{Path.GetRelativePath(Repository.Root, path).Replace('\\', '/')}:{lines.GetLineFromPosition(creation.SpanStart).LineNumber + 1}")
        ];
    }

    private static string SimpleName(TypeSyntax type) => type switch
    {
        QualifiedNameSyntax qualified => SimpleName(qualified.Right),
        GenericNameSyntax generic     => generic.Identifier.ValueText,
        IdentifierNameSyntax name     => name.Identifier.ValueText,
        _                             => "",
    };
}
