---
verified: 2026-11-29
pins:
  - Microsoft.CodeAnalysis.Analyzers 5.9.0
  - sdk 11.0.1xx
source: a build of src/CodoMetis.TypeKit.Analyzers on 2026-11-29 with the last header of AnalyzerReleases.Shipped.md replaced by `## Release 2.4.0-preview.1`, and dotnet/roslyn's src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/Core/MetaAnalyzers/ReleaseTrackingHelper.cs, read the same day
turned-on: decision 134 (a preview ships no analyzer rule as contract, and ChangelogTests asks a dated preview for no `## Release` header)
test: none, a build error of the analyzer project, which the edit the source line names repeats
---

# KB-067. Analyzer release tracking takes a release header only when its version is a `System.Version`, so a prerelease version fails the build with RS2007

- **A prerelease header is refused.** With `## Release 2.4.0-preview.1` in `AnalyzerReleases.Shipped.md`, the
  analyzer project fails to build: `RS2007 Analyzer release file 'AnalyzerReleases.Shipped.md' has a missing or
  invalid release header '## Release 2.4.0-preview.1'`. Under this repository's warnings as errors that is the
  build's failure.
- **The reason is the parser.** Release tracking reads what follows `## Release` with `System.Version.TryParse`,
  which takes two to four numbers and no label. `2.4.0` passes, and `2.4.0-preview.1`, `2.4.0-rc.1` and
  `2.4.0+build` do not.
- **So a rule can be recorded as shipped only under a stable version.** A prerelease of this repository leaves its
  rules in `AnalyzerReleases.Unshipped.md`, and the stable version moves them to `## Release <version>`.
