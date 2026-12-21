#!/usr/bin/env bash
# Builds each web consumer under two .NET installations and runs what builds, one folder per cell in $1:
#   alone   SDK 11.0.100 the only SDK in its dotnet root ($SDK11_ALONE)
#   beside  SDK 11.0.100 with an SDK 10 in the same dotnet root ($SDK11_BESIDE)
# A cell is a copy of this folder, so no cell reads another's obj. What it writes per cell: build.log, run.log,
# and a block in summary.txt with the SDK, the build's exit code, each diagnostic once, the Metalama and
# CodoMetis.TypeKit packages the restore resolved with their source, and what the host printed.
# Usage: SDK11_ALONE=~/.dotnet-sdk11-ga/dotnet SDK11_BESIDE=/usr/local/share/dotnet/dotnet \
#        TYPEKIT_FEED=<folder of the packed 2.4.0-preview.1> NUGET_PACKAGES=<empty folder> ./matrix.sh <out-dir> [filter]
set -u
here="$(cd "$(dirname "$0")" && pwd)"
out="${1:?out-dir}"
filter="${2:-}"
: "${SDK11_ALONE:?}" "${SDK11_BESIDE:?}" "${TYPEKIT_FEED:?}" "${NUGET_PACKAGES:?}"
# The feed of the packed version, beside nuget.config's nuget.org. Absolute, since a cell builds in its own folder.
feed="$(cd "$TYPEKIT_FEED" && pwd)" || exit 1
mkdir -p "$out"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_UI_LANGUAGE=en DOTNET_NOLOGO=1 DOTNET_MULTILEVEL_LOOKUP=0

# cell <name> <alone|beside> <OneProject|Host> [-p:...]
cell() {
  local name="$1" where="$2" project="$3"; shift 3
  [[ -n "$filter" && "$name" != *"$filter"* ]] && return
  local dotnet="$SDK11_ALONE"; [[ "$where" == beside ]] && dotnet="$SDK11_BESIDE"
  local dir="$out/$name"
  rm -rf "$dir"; mkdir -p "$dir"
  cp -R "$here/src" "$here/OneProject" "$here/Domain" "$here/Host" "$here/Directory.Build.props" "$here/nuget.config" "$here/global.json" "$dir/"
  export DOTNET_ROOT="$(dirname "$dotnet")"
  # No shared compiler and no reused node, so a cell starts its own compiler and leaves none behind. It stops
  # no process: other work on the machine may be building.
  (cd "$dir" && "$dotnet" build "$project/$project.csproj" -p:RestoreAdditionalProjectSources="$feed" -p:UseSharedCompilation=false -nodeReuse:false "$@") > "$dir/build.log" 2>&1
  local code=$?
  {
    echo "== $name: SDK $(cd "$dir" && "$dotnet" --version), installed SDKs $("$dotnet" --list-sdks | cut -d' ' -f1 | tr '\n' ' ')| $project $* -> build exit $code"
    grep -oE '(error|warning) [A-Z]+[0-9]+: [^[]*' "$dir/build.log" | sort -u | cut -c1-420
    # What the restore resolved, from the assets file of the project built, and where each of ours came from.
    grep -oE '"(Metalama\.(Framework|Compiler)|CodoMetis\.TypeKit[A-Za-z.]*|Microsoft\.AspNetCore\.OpenApi)/[^"]+"' "$dir/$project/obj/project.assets.json" 2> /dev/null | sort -u | tr -d '"' | tr '\n' ' '
    echo
    for metadata in "$NUGET_PACKAGES"/codometis.typekit*/*/.nupkg.metadata; do
      [[ -f "$metadata" ]] || continue
      grep -q "$(basename "$(dirname "$metadata")")" "$dir/$project/obj/project.assets.json" 2> /dev/null || continue
      echo "   $(basename "$(dirname "$(dirname "$metadata")")")/$(basename "$(dirname "$metadata")") from $(grep -oE '"source": "[^"]*"' "$metadata" | cut -d'"' -f4)"
    done
    if [[ $code -eq 0 ]]; then
      # The host that runs it: the cell's own installation if it has the target's runtime, the other one if not
      # (SDK 11 alone has no .NET 10 runtime).
      local dll; dll="$(ls "$dir/$project"/bin/Debug/*/"$project.dll")"
      local host="$dotnet"
      [[ "$dll" == *net10.0* ]] && ! "$dotnet" --list-runtimes | grep -q 'Microsoft.AspNetCore.App 10\.' && host="$SDK11_BESIDE"
      DOTNET_ROOT="$(dirname "$host")" perl -e 'alarm 90; exec @ARGV' "$host" "$dll" > "$dir/run.log" 2>&1
      echo "   run exit $? on $(dirname "$host"): $(grep -E '^(runtime|bound|openapi|openapi-component)=' "$dir/run.log" | tr '\n' ' ')$(grep -m1 -oE '^Unhandled exception\. .{0,200}' "$dir/run.log")"
    fi
    echo
  } | tee -a "$out/summary.txt"
}

[[ -z "$filter" ]] && : > "$out/summary.txt"
for where in alone beside; do
  for tfm in net11.0 net10.0; do
    id="$where-$tfm"
    # The packages packed from the working tree (Metalama 2027.0.9-preview).
    cell "$id-preview-web-only"   "$where" OneProject -p:Tfm=$tfm -p:NoOpenApi=true
    cell "$id-preview-one"        "$where" OneProject -p:Tfm=$tfm
    cell "$id-preview-split"      "$where" Host       -p:Tfm=$tfm
    # 2.3.1 as published (Metalama 2026.1.30): the control, and what a 2.3.x consumer meets.
    cell "$id-2.3.1-web-only"     "$where" OneProject -p:Tfm=$tfm -p:TypeKit=2.3.1 -p:NoOpenApi=true
    cell "$id-2.3.1-one"          "$where" OneProject -p:Tfm=$tfm -p:TypeKit=2.3.1
    cell "$id-2.3.1-split"        "$where" Host       -p:Tfm=$tfm -p:TypeKit=2.3.1
    # The ways out for 2.3.x.
    cell "$id-2.3.1-split-private"   "$where" Host       -p:Tfm=$tfm -p:TypeKit=2.3.1 -p:PrivateGenerators=true
    cell "$id-2.3.1-one-2027"        "$where" OneProject -p:Tfm=$tfm -p:TypeKit=2.3.1 -p:MetalamaFramework=2027.0.9-preview
    cell "$id-2.3.1-split-2027"      "$where" Host       -p:Tfm=$tfm -p:TypeKit=2.3.1 -p:MetalamaFramework=2027.0.9-preview
  done
done
# The newest 2026.1 patch, where 2.3.1 fails: is the failure still there?
cell "alone-net11.0-2.3.1-web-only-2026.1.32" alone  OneProject -p:TypeKit=2.3.1 -p:NoOpenApi=true -p:MetalamaFramework=2026.1.32
cell "alone-net11.0-2.3.1-one-2026.1.32"      alone  OneProject -p:TypeKit=2.3.1 -p:MetalamaFramework=2026.1.32
cell "beside-net11.0-2.3.1-one-2026.1.32"     beside OneProject -p:TypeKit=2.3.1 -p:MetalamaFramework=2026.1.32
# Microsoft.AspNetCore.OpenApi 11.0.0 in a net10.0 project: does it restore at all?
cell "alone-net10.0-preview-one-openapi11"    alone  OneProject -p:Tfm=net10.0 -p:OpenApi=11.0.0
