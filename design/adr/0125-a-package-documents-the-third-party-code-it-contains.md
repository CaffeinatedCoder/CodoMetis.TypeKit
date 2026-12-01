# 0125. A package documents the third-party code it contains, and its dependencies' licenses are checked, not listed

Date: 2026-10-30
Status: open

Context: 2026-10-30, #180. A project outside this repository ships a `THIRD-PARTY-NOTICES.TXT` generated from
its dependencies, and the question was whether the public repositories should document third-party licenses
the same way. This record is an engineering rule for this repository, not legal advice. It rests on what the
MIT and Apache-2.0 texts ask for: the notice and, for Apache-2.0, the license and any `NOTICE` travel with
copies of the licensed work that are redistributed.

## Decision

**What a package contains decides what it documents.**

1. **A package that contains only this repository's code carries no notices file.** Every package does today.
   Its license is the `PackageLicenseExpression`, its copyright the `Copyright` property, and its dependencies
   the nuspec's list, which NuGet restores with each dependency's own package and license.
2. **A package that contains third-party code carries a `THIRD-PARTY-NOTICES.txt` inside the artifact.**
   Third-party code is an assembly bundled or merged into the package, source copied into `src/`, or a binary
   or container release of an application. The file lists what the artifact contains and nothing else, so it is
   built from the shipping projects' closure alone (no test, tool or spike package), holds the license text of
   each entry rather than a link, and is regenerated in the release workflow, never by hand. Copied source also
   keeps its original header.
3. **Dependencies' licenses are checked, not listed.** A conventions test holds every package a shipping
   project resolves to an allow-list of SPDX ids, and fails a package with only a `licenseUrl` unless an
   exceptions list names it with a reason (#181). The allow-list starts at MIT, Apache-2.0, BSD-2-Clause,
   BSD-3-Clause and ISC; #181 measures what the shipping closure declares, and the list is that and no wider.
4. **No SBOM is shipped.** GitHub's dependency graph exports one (SPDX 2.3, `GET /repos/{owner}/{repo}/dependency-graph/sbom`),
   which is an inventory. GitHub's documentation says it does not retrieve license information for
   dependencies, so it is not the license record.
5. **Not adopted.** A notices file for a library that bundles nothing: it would list packages the artifact
   does not contain, test packages among them, and say nothing the nuspec does not. REUSE headers on every file:
   every file is under the one MIT license, so there is no per-file license to declare.

The other public repositories take the same rule and write it down where they keep their contributor guide.

## Evidence

- **Package contents, 2026-10-30, 2.4.0.** `dotnet pack CodoMetis.TypeKit.slnx -c Release` gives seven `.nupkg`.
  Each holds its nuspec, `README.md`, its own assembly and that assembly's XML documentation; the analyzers hold
  `CodoMetis.TypeKit.Analyzers.dll` and `CodoMetis.TypeKit.Analyzers.CodeFixes.dll` under `analyzers/dotnet/cs`.
  No third-party assembly is in any of them.
- **Dependencies.** `CodoMetis.TypeKit.Generators` depends on `Metalama.Framework` 2026.1.30 and
  `CodoMetis.TypeKit`; `CodoMetis.TypeKit` on `CodoMetis.TypeKit.Analyzers`. Each nuspec has
  `<license type="expression">MIT</license>` and `<copyright>Copyright (c) 2026 CaffeinatedCoder</copyright>`.
- **No copied code.** A search of `src/` for "adapted from", "ported from", "copied from", "derived from" and
  copyright lines finds prose only.
- **The generated file that prompted this.** 102 entries (81 MIT, 16 Apache-2.0, 2 PostgreSQL, 1 BSD-3-Clause),
  test and tooling packages (`xunit.v3`, `Moq`, `coverlet.MTP`, `Microsoft.NET.Test.Sdk`) among them, and no
  license text in it, only each SPDX id and a link to licenses.nuget.org. For an application that ships its
  dependencies, listing them is right. It would be wrong here on both counts: it would list what no package
  of ours contains, and a link is not the text.
- **GitHub's SBOM** for this repository lists 187 packages, test and tooling packages included.
- **What the shipping closure declares, 2026-12-01 (#181).** Read from the restore output of the eight project
  files under `src/` (the seven packages and the code fixes nested in the analyzers) and each resolved package's
  nuspec, distinct packages per target: `net10.0` resolves 20, 19 by expression (18 MIT, Serilog Apache-2.0) and
  one by license file (`Metalama.Compiler`, whose `LICENSE.md` is the MIT text); `net11.0` resolves 10, all MIT by
  expression; `netstandard2.0` resolves 25, 23 MIT by expression and two by `licenseUrl` alone
  (`NETStandard.Library` 2.0.3, whose `LICENSE.TXT` is the MIT text, and its dependency
  `Microsoft.NETCore.Platforms` 1.1.0, under the Microsoft .NET Library terms; the SDK references both for the
  build of a `netstandard2.0` project, and the analyzer package neither depends on them nor contains them). None
  declares no license. So rule 3's list is MIT and Apache-2.0, `AllowedLicenses` in `DependencyLicenseTests`, and
  its `Exceptions` names those three packages, each with what it declares and why.
- **Package contents, 2026-12-01 (#181).** The seven packages hold ten assemblies, each named after a project
  file under `src/`. The packaging tests already pack every package once per run, so `PackageContentsTests` reads
  those and packs nothing of its own.

## Consequences

- No file is added to any package, and nothing new is maintained, until a package starts to contain third-party
  code. Rule 2 then applies from that pull request on.
- Rule 2 had no guard when this was written. Since #181, `PackageContentsTests` fails a package that packs an
  assembly no project under `src/` builds without a `THIRD-PARTY-NOTICES.txt`. An assembly merged into one of
  ours, and source copied into `src/`, still have none.
- A new package reference whose license is not allowed fails the conventions tests (`DependencyLicenseTests`)
  until its `AllowedLicenses` or `Exceptions` is changed on purpose, in a pull request that says why.
- A README sentence that says the packages contain only TypeKit's code would be a promise, and needs a claim in
  `test/oracles/claims.json` and the test that holds it. It is not written here.
