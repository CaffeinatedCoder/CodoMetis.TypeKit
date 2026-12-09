# 0158. An Error's new form, found after its version's tag, reports at Warning under its id

Date: 2026-12-09
Status: accepted

Context: 2026-12-09, issue #401, from the roadmap's "Gaps, in any 2.x": CMTK0003 and a `Task.WhenAny` of held tasks.
2.3.0 made a `WhenAny` of tasks the caller holds silent, since it completes with one of them
([decision 119](0119-a-gap-found-before-the-tag-ships-in-that-release.md)). That is true only where the caller reads
the tasks again or uses the winner. `var first = LoadAsync(); var second = LoadAsync(); await Task.WhenAny(first, second);`
reads them nowhere else and loses both results. 2.3.0 code can contain the form, 2.3.0 is tagged, and CMTK0003 is an
Error, so [decision 34](0034-errors-fixed-within-major-version-warnings.md) keeps it from reporting the form in 2.x.

## Decision

**CMTK0003 reports the form under its own id at Warning**, with a second descriptor: its own message, the same
title, category and help link. A minor version may teach a Warning a form (decision 34), and the id stays the one a
reader searches for, suppresses with `#pragma` or sets with `dotnet_diagnostic.CMTK0003.severity`, which sets both
descriptors. A build that treats warnings as errors can fail on update; the changelog's Changed section says so.

**What is reported.** A task held in a local or a private field, alone or in an array or a list, at its reference in
a `Task.WhenAny`, `Task.WhenEach` or `Task.WaitAny` that loses what it returns: dropped, awaited as a statement,
converted to a plain `Task`, waited for with `Wait`, a `WhenEach` drained by a loop that never reads its variable, and
`WaitAny` in any use, whose index hands back no task. Every read of the storage writes into it (an assignment, an
element, `Add`, `AddRange`, `Insert`) or is such a combinator's argument, and every value written into it is a task the
body made: a call that returns a task of a `Result` or an `Option`, an assertion of CodoMetis.TypeKit.Testing, an
array, a collection expression or a new collection of them, or a sequence of them a call made, through `?:`, `??`,
`switch`, `ConfigureAwait` and `WaitAsync`. So no other owner holds the task. A private field is judged only where its
type is declared once, in the file of the combinator, so every read is in sight. `WhenEach` and `WaitAny` are the
siblings the variant catalogue found (decision 95).

**What stays silent.** A parameter's task and any task from elsewhere (`out var`, a copy of another storage); a task
read again anywhere in the body, awaited, discarded with `_ =` or read once; a winner that is used; a combinator
discarded or held; a field that is not private or whose type is partial or declared in another file; a combinator that
also takes a task the statement made, which the Error reports at the statement.

**Release tracking.** `AnalyzerReleases.*.md` records one severity per id, so the second descriptor carries
`#pragma warning disable RS2001` with a pointer here. The Analyzers README's table lists the id at its most severe
descriptor, Error, which its severity test reads, and names the Warning in the row and the rule's section.

## Consequences

- An Error's gap found after its version's tag need not wait for the next major where the form can be judged without
  false reports: it can report at Warning under the same id. At 3.0.0 this Warning may join the Error.
- The Error's other descriptor is unchanged; `DroppedTaskVariantTests` holds both.
