---
verified: 2026-12-03
pins:
  - external .NET-SDK 11.0.100
  - external Metalama.Framework 2026.1.34
  - external setup-dotnet 5.4.0
source: measured 2026-11-29 with a `dotnet new web` project on the published CodoMetis.TypeKit.Generators 2.3.1, on macOS arm64 (SDK 9.0.321, 10.0.404 and 11.0.100 in /usr/local/share/dotnet, SDK 11.0.100 alone in ~/.dotnet-sdk11-ga) and in a Linux arm64 container of mcr.microsoft.com/dotnet/sdk:10.0 (SDK 10.0.404 in /usr/share/dotnet, SDK 11.0.100 put into /opt/dotnet-alone by dotnet-install.sh); actions/setup-dotnet's README and src/installer.ts at 26b0ec1 (v5.4.0), read the same day; the log of the sdk-alone job's first run on a hosted runner (pull request 295, run 46305813748, image ubuntu-26.04 20261122.9.1, x64)
turned-on: decision 135 (the sdk-alone job gives setup-dotnet a directory of its own, and its control asks Metalama)
test: none, a measurement of .NET installations; the consumer smoke test's --sdk-alone control repeats it on every run of the pack lane
---

# KB-068. Metalama 2026.1 searches for an older SDK in the .NET installation of the running `dotnet`, and in no other on the machine

When Metalama's compiler cannot load an analyzer of the SDK, it looks for a compatible one in an older SDK, and its
`LAMA0625` says it "searched all .NET SDKs installed on this machine" and ends with "Installed SDKs found:".

**The search is the running installation.** With `PATH` and `DOTNET_ROOT` on a directory that holds SDK 11.0.100
alone, a web project on the 2.3.1 packages (`Metalama.Framework` 2026.1.30, `Metalama.Compiler` 2026.1.20) fails with
`LAMA0625` for `Microsoft.CodeAnalysis.Razor.Compiler.dll` and "Installed SDKs found: 11.0.100.", while the
platform's default location on the same machine holds an older SDK: `/usr/local/share/dotnet` with 10.0.404 and
9.0.321 on macOS, `/usr/share/dotnet` with 10.0.404 on Linux. From the default location on macOS the same project
builds, with `LAMA0617` (KB-066). So what the message lists is what `dotnet --list-sdks` of the running `dotnet`
lists.

**`actions/setup-dotnet` 5.4.0 installs into `DOTNET_INSTALL_DIR`**, adds that directory to `PATH` and exports
`DOTNET_ROOT`. Its default on Ubuntu is `/usr/share/dotnet`, the installation of the runner's image, which on
`ubuntu-26.04` lists twelve SDKs from 8.0.134 to 11.0.100. With the variable set before the action, the SDK it
installs is alone in its installation, and on the hosted runner the same project fails there the same way:
`LAMA0625`, "Installed SDKs found: 11.0.100."

**The action installs the LTS release's base runtime first, into the same directory.** Its log shows two runs of the
install script: `--runtime dotnet --channel LTS`, which today is .NET 10.0.15, and then the SDK asked for,
`--channel 11.0.1xx`. So the installation lists `Microsoft.NETCore.App` 10.0.15 and 11.0.0 and
`Microsoft.AspNetCore.App` 11.0.0 alone: a `net10.0` console application starts there, and a `net10.0` web
application does not ("Framework: 'Microsoft.AspNetCore.App', version '10.0.0'", found 11.0.0). A runtime is no SDK
and has no analyzers, and Metalama's message lists none for it.

**An installation with SDK 11 and no runtime beside its own builds this repository and runs none of its `net10.0`
output.** That is one made by the install script, not by the action. The solution
builds and packs there, the `net10.0` targets from the targeting packs NuGet restores. A `net10.0` dll exits 150,
"You must install or update .NET", unless its runtime configuration rolls forward (`RollForward` `Major`), and then
it runs on .NET 11.

**A `net10.0` ASP.NET Core application started on .NET 11 by roll-forward answers as ASP.NET Core 11 does.** The
orders service of `docs/walkthrough.md`, built for `net10.0` and started with `DOTNET_ROLL_FORWARD=Major` where the
only runtime is 11.0.0, answers a body its value objects refuse with a validation problem that carries the
converter's message, which is KB-062's answer for ASP.NET Core 11, not the 400 problem the page states for 10.

**What Metalama bundles is no other installation.** The same build where SDK 11.0.100 is alone also warns
`LAMA0617` for `Microsoft.AspNetCore.App.Analyzers.dll`, "supplied ... from .NET SDK 10.0.401" with 2026.1.30 and
"10.0.404" with 2026.1.33. That copy is in the `Metalama.Compiler` package itself (`sdkAnalyzers/`, 2026.1.20 and
2026.1.22), not in a .NET installation, and the Razor compiler has none there, so `LAMA0625` stands. Re-read
2026-11-30 on macOS with `Metalama.Framework` 2026.1.33: the search and its message are as above.

Re-read 2026-12-03 on macOS with `Metalama.Framework` 2026.1.34, which brings the same `Metalama.Compiler` 2026.1.22:
where SDK 11.0.100 is alone the web project fails with `LAMA0625` for the Razor compiler, "Installed SDKs found:
11.0.100.", and warns `LAMA0617` for `Microsoft.AspNetCore.App.Analyzers.dll`, supplied "from .NET SDK 10.0.404".

Not measured: Windows, and the search of Metalama 2027, which takes nothing from another SDK on SDK 11.0.100
(KB-066).
