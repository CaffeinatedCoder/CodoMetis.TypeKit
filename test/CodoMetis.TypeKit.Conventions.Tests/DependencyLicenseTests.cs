using System.Security.Cryptography;
using System.Xml.Linq;

namespace CodoMetis.TypeKit.Conventions.Tests;

/// <summary>
/// Every package a shipping project resolves is under a license decision 125 allows
/// (design/adr/0125, its rule 3): the packages are MIT, and a reference under a license that conflicts
/// with it would pass every build and flow to consumers.
/// </summary>
/// <remarks>
/// <para>
/// Read from the restore output of every project under <c>src/</c>, per target framework, and from the nuspec
/// NuGet extracted for each resolved package, so a license that arrives transitively is seen as well as a
/// direct reference's, and nothing is downloaded. Every resolved package is held, a build-only one too
/// (<c>PrivateAssets="all"</c>, the SDK's implicit references): what a shipped assembly is built with is
/// reviewed like what it depends on. <c>test/</c>, <c>tools/</c> and <c>spikes/</c> are never shipped and are
/// outside the rule, as are the targeting packs of the shared frameworks, which are no package reference.
/// </para>
/// <para>
/// Measured 2026-12-01 on <c>release/2.4.0</c>, distinct packages per target: <c>net10.0</c> resolves 20, of which
/// 19 declare an expression (18 MIT, Serilog Apache-2.0) and one a license file (Metalama.Compiler);
/// <c>net11.0</c> resolves 10, every one MIT by expression; <c>netstandard2.0</c>, the analyzers and their code
/// fixes, resolves 25, of which 23 declare MIT and two only a <c>licenseUrl</c> (NETStandard.Library and
/// Microsoft.NETCore.Platforms, the SDK's implicit reference). None declares no license. So the allow-list is
/// the two expressions found, and the exceptions are those three packages.
/// </para>
/// <para>
/// An expression is matched whole. A compound one (<c>MIT OR Apache-2.0</c>, <c>Apache-2.0 WITH LLVM-exception</c>)
/// fails until the list names it as written, since which half applies is a reading, not a lookup. Both lists
/// are held to what is resolved: an entry nothing declares fails, so neither grows wider than the closure.
/// </para>
/// </remarks>
public sealed class DependencyLicenseTests
{
    /// <summary>The SPDX expressions a resolved package may declare. Decision 125 sets the list; widen it there and here.</summary>
    private static readonly string[] AllowedLicenses = ["MIT", "Apache-2.0"];

    /// <summary>
    /// The packages that declare no expression and were read by hand. An entry holds only while the package
    /// declares exactly <see cref="LicenseException.Declares"/>, as a failure prints it: for a license file
    /// that includes the hash of its text, so a version that changes the text is read again.
    /// </summary>
    private static readonly LicenseException[] Exceptions =
    [
        new("Metalama.Compiler",
            "the license file LICENSE.md (SHA-256 d7a68596ab69b06f51ca278a6545148e4269a9381c26d597c13df5d88e08cf5b)",
            "The file is the MIT text, copyright .NET Foundation and Contributors: the fork of Roslyn that Metalama compiles with. " +
            "Read 2026-12-01 in 2027.0.6-preview. It reaches consumers through Metalama.Framework."),

        new("NETStandard.Library",
            "only the licenseUrl https://github.com/dotnet/standard/blob/master/LICENSE.TXT",
            "2.0.3 predates license expressions; the LICENSE.TXT in the package is the MIT text, copyright .NET Foundation and " +
            "Contributors. Read 2026-12-01. The SDK references it for a netstandard2.0 project, for the build alone: the analyzer " +
            "package declares no dependency and contains none of it."),

        new("Microsoft.NETCore.Platforms",
            "only the licenseUrl http://go.microsoft.com/fwlink/?LinkId=329770",
            "Not MIT: 1.1.0 is under the Microsoft .NET Library terms (dotnet_library_license.txt in the package, read 2026-12-01). " +
            "It arrives only as a dependency of NETStandard.Library 2.0.3, holds a runtime.json and no assembly, is used for the build " +
            "alone and redistributed by nothing: the analyzer package declares no dependency and contains none of it."),
    ];

    public static TheoryData<string> ShippingProjectFiles => [.. Repository.ShippingProjectFiles()];

    /// <summary>The floor: a rule over discovered projects and their restore output passes on nothing found.</summary>
    [Fact]
    public void The_shipping_projects_and_the_packages_they_resolve_are_found()
    {
        var projects = Repository.ShippingProjectFiles();
        var packages = projects.SelectMany(Repository.ResolvedPackagesByTarget).ToList();

        projects.Count.ShouldBeGreaterThanOrEqualTo(6, string.Join(", ", projects));
        projects.ShouldContain(project => project.Count(character => character == '/') > 2,
            "No project nested in a package's folder was found, so the code fixes' own packages are not read.");
        packages.Select(package => package.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count().ShouldBeGreaterThanOrEqualTo(30);
        packages.Select(package => package.Target).Distinct(StringComparer.Ordinal).Count()
                .ShouldBeGreaterThanOrEqualTo(3, "The packages target net10.0, net11.0 and netstandard2.0, and each resolves packages of its own.");
    }

    [Theory]
    [MemberData(nameof(ShippingProjectFiles))]
    public void Every_resolved_package_is_under_an_allowed_license(string project)
    {
        var refused = new List<string>();

        foreach (var package in Repository.ResolvedPackagesByTarget(project))
        {
            var license = Declared(package);

            if (license.Expression is { } expression)
            {
                if (!AllowedLicenses.Contains(expression, StringComparer.Ordinal))
                    refused.Add($"{project} ({package.Target}) resolves {package.Id} {package.Version}, whose nuspec declares {license.Text}. " +
                                $"That is not on the allow-list ({string.Join(", ", AllowedLicenses)}).");
            }
            else if (!Exceptions.Any(exception => exception.Covers(package, license)))
            {
                var named = Exceptions.Any(exception => string.Equals(exception.Id, package.Id, StringComparison.OrdinalIgnoreCase));

                refused.Add($"{project} ({package.Target}) resolves {package.Id} {package.Version}, whose nuspec declares {license.Text}. " +
                            (named ? "That is not what its entry in Exceptions was read against." : "No entry in Exceptions names it."));
            }
        }

        refused.ShouldBeEmpty(
            "Decision 125 (design/adr/0125) holds every package a shipping project resolves to an allow-list of SPDX license " +
            "expressions. Drop the reference; or, in a pull request that says why, add the expression to AllowedLicenses, or read the " +
            "package's license and name the package in Exceptions with exactly what it declares and the reason.");
    }

    /// <summary>
    /// The list is what the shipping closure declares and no wider (decision 125). It is the positive control
    /// too: with the nuspecs unread, or read wrongly, no package would declare either expression.
    /// </summary>
    [Fact]
    public void Every_allowed_license_is_one_a_resolved_package_declares()
    {
        var declared = Resolved().Select(Declared).Select(license => license.Expression).OfType<string>().ToHashSet(StringComparer.Ordinal);

        AllowedLicenses.Where(license => !declared.Contains(license)).ShouldBeEmpty(
            "No package a shipping project resolves declares these expressions any more. Remove them from AllowedLicenses: " +
            "the list is what the shipping closure declares and no wider (design/adr/0125).");
    }

    /// <summary>An exception outlives its package silently otherwise, and would cover it again under another license.</summary>
    [Fact]
    public void Every_exception_names_a_resolved_package_and_what_it_declares()
    {
        var resolved = Resolved().Select(package => (Package: package, License: Declared(package))).ToList();

        foreach (var exception in Exceptions)
        {
            exception.Reason.ShouldNotBeNullOrWhiteSpace($"The exception for {exception.Id} gives no reason.");

            resolved.ShouldContain(entry => exception.Covers(entry.Package, entry.License),
                $"No shipping project resolves {exception.Id} declaring {exception.Declares} any more. Remove the exception, or read the " +
                "license again and correct what it names.");
        }
    }

    private static List<ResolvedPackage> Resolved() => [.. Repository.ShippingProjectFiles().SelectMany(Repository.ResolvedPackagesByTarget)];

    /// <summary>
    /// What the package's nuspec declares. <c>license</c> wins over <c>licenseUrl</c>, which NuGet writes
    /// beside it for old clients. Elements by local name: the nuspec's XML namespace varies with the features
    /// a package uses.
    /// </summary>
    private static License Declared(ResolvedPackage package)
    {
        var metadata = XDocument.Load(package.Nuspec).Descendants().Single(element => element.Name.LocalName == "metadata");
        var license  = metadata.Elements().SingleOrDefault(element => element.Name.LocalName == "license");
        var url      = metadata.Elements().SingleOrDefault(element => element.Name.LocalName == "licenseUrl")?.Value.Trim();

        if (license is null)
            return new License(null, string.IsNullOrEmpty(url) ? "no license" : $"only the licenseUrl {url}");

        var value = license.Value.Trim();

        switch ((string?)license.Attribute("type"))
        {
            case "expression":
                return new License(value, $"the license expression {value}");

            case "file":
                var file = Path.Combine(package.Directory, value.Replace('\\', '/'));

                return new License(null, File.Exists(file)
                    ? $"the license file {value} (SHA-256 {Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)))})"
                    : $"the license file {value}, which the package does not contain");

            case var type:
                return new License(null, $"a license of the unknown type '{type}' ({value})");
        }
    }

    /// <summary>The SPDX expression, or <see langword="null"/> where the package declares none, and the declaration in words.</summary>
    private sealed record License(string? Expression, string Text);

    private sealed record LicenseException(string Id, string Declares, string Reason)
    {
        public bool Covers(ResolvedPackage package, License license) =>
            string.Equals(Id, package.Id, StringComparison.OrdinalIgnoreCase) && string.Equals(Declares, license.Text, StringComparison.Ordinal);
    }
}
