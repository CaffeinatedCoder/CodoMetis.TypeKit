---
verified: 2026-12-09
pins:
  - sdk 11.0.1xx
  - external System.Text.Json 11.0.1
  - external System.Text.Json 10.0.16 within 10
source: measured on runtimes 10.0.15 and 11.0.0 with SDK 11.0.100 (test/CodoMetis.TypeKit.Facts/KB084.cs; spikes/OpenGenericPatchConverter, JIT and Native AOT on osx-arm64); dotnet/runtime pull request 123209 ("JsonConverterAttribute now supports open generic converter types on generic types when the type parameter arity matches"), listed in What's new in .NET 11 libraries; re-read 2026-12-09 at the 11.0.1 servicing release, KB084.cs on runtimes 10.0.15 and 11.0.1 with SDK 11.0.101, unchanged; the Native AOT rows were not re-run; re-read 2026-12-09 at 10.0.16 from dotnet/runtime's compare of v10.0.15 and v10.0.16, which changes no file under System.Text.Json
turned-on: issue 262 and decision 146 (Patch<T> keeps its registry on net11.0)
test: test/CodoMetis.TypeKit.Facts/KB084.cs
---

# KB-084. System.Text.Json 11 closes an open generic converter over the type's arguments, and the generator needs it accessible

`[JsonConverter(typeof(BoxConverter<>))]` on `Box<T>`:

| | System.Text.Json 10.0.15 | System.Text.Json 11.0.0 and 11.0.1 |
|---|---|---|
| Reflection resolver | refuses at run time (`ContainsGenericParameters`) | `BoxConverter<T>` for each `Box<T>`, made with `MakeGenericType` |
| Source generator, converter public | SYSLIB1220, no metadata for `Box<T>` | `new BoxConverter<T>()` in the context's code, the arguments closed |
| Source generator, converter internal to another assembly | SYSLIB1220 | SYSLIB1220 ("is not a converter type or does not contain an accessible parameterless constructor") and SYSLIB1030, no metadata for `Box<T>` |

**Under Native AOT** (ILCompiler 11.0.0, measured in spikes/OpenGenericPatchConverter): the context's path reads and
writes, and so does the reflection resolver for a `Box<T>` at the root of the call, where the context already
compiled the closed converter.

**The generator generates nothing for `T`.** Behind the converter it sees no `T`, as behind a factory: a class `T`
must still be listed in the context, and the serializer's refusal names it.

**What it does not change.** A context compiled against an assembly whose attribute names a factory keeps calling
that factory, whichever assembly it runs against; the attribute is read when the context is compiled.

**The 10.0.15 pin is this fact's subject, so it is compared within the 10 line.** The fact compares System.Text.Json
10 with 11, so an 11 is no newer version of it, and the pin says `within 10`: `docs-query due --nuget` lists it for a
later 10 and never for an 11. Reviewed 2026-12-03 for 2.4.0-preview.3 and 2026-12-09 at 11.0.1, and left as measured:
NuGet's 10.0.16 is no runtime installed here, and the pin moved to it on 2026-12-09 for 2.4.0-preview.4 without a run:
the 10.0.16 servicing release changes no file of System.Text.Json (dotnet/runtime, `v10.0.15...v10.0.16`, 206
files).
