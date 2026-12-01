// C# 15's unions and closed classes, and a compiler that compiles them, are the net11.0 run's: Microsoft.CodeAnalysis
// 5.9.0 there, 5.0.0 on net10.0, which parses neither.
#if NET11_0_OR_GREATER
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CodoMetis.TypeKit.Facts;

/// <summary>Compiles C# 15 in-process against the running .NET 11, for the facts about what the compiler says of a type.</summary>
internal static class Roslyn
{
    public static readonly CSharpParseOptions Parse = new(LanguageVersion.Preview);

    private static readonly CSharpCompilationOptions Options = new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable);

    /// <summary>The running framework's managed assemblies, as the runtime lists them; on Windows its folder also holds native <c>*.dll</c> files (CS0009).</summary>
    private static readonly Lazy<MetadataReference[]> Framework = new(() =>
        [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
             .Where(path => string.Equals(Path.GetDirectoryName(path), Path.GetDirectoryName(typeof(object).Assembly.Location), StringComparison.OrdinalIgnoreCase))
             .Select(path => MetadataReference.CreateFromFile(path))]);

    public static CSharpCompilation Compile(string name, string source, params MetadataReference[] references) =>
        CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(source, Parse)], [.. Framework.Value, .. references], Options);

    /// <summary>The compilation as a reference to another, read from its emitted image as a library on disk would be.</summary>
    public static MetadataReference Emit(CSharpCompilation compilation)
    {
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        emitted.Success.ShouldBeTrue(string.Join(Environment.NewLine, emitted.Diagnostics));
        return MetadataReference.CreateFromImage(ImmutableArray.Create(image.ToArray()));
    }

    public static IEnumerable<string> Errors(Compilation compilation) =>
        compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.Id);
}
#endif
