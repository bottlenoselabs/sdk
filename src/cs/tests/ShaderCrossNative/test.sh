#!/usr/bin/env bash
# Builds and runs a small app (Program.cs) against the bottlenoselabs.SDL.ShaderCross.Native and bottlenoselabs.SDL.Native packages
# in nupkg/, as an app from NuGet would: it compiles HLSL to SPIR-V with SDL_shadercross, and checks that it loaded one SDL.
#
# Usage: src/cs/tests/ShaderCrossNative/test.sh
#   Pack both first: dotnet pack src/cs/production/GameEngine/SDL.Native, then src/cs/production/GameEngine/SDL.ShaderCross.Native. Needs this computer's SDL in lib/<runtime identifier>/SDL/ and
#   SDL_shadercross in lib/<runtime identifier>/SDL_shadercross/: ext/build-sdl.sh and ext/build-shadercross.sh (CI downloads them).
set -euo pipefail
cd "$(dirname "$0")"
root="$(cd ../../../.. && pwd)"

package="$(find "$root/nupkg" -maxdepth 1 -name "bottlenoselabs.SDL.ShaderCross.Native.[0-9]*.nupkg" | head -n 1)"
[[ -n "$package" ]] || { echo "No bottlenoselabs.SDL.ShaderCross.Native package in nupkg/; run: dotnet pack src/cs/production/GameEngine/SDL.ShaderCross.Native" >&2; exit 1; }
version="$(basename "$package" .nupkg)"
version="${version#bottlenoselabs.SDL.ShaderCross.Native.}"

# Outside this repository, so its build settings don't apply, with a NuGet cache of its own: the packages' version may be reused
work="$(cd "$(mktemp -d)" && pwd -P)"
trap 'rm -rf "$work"' EXIT
cp Program.cs ShaderCrossNative.csproj "$work/"
cat > "$work/nuget.config" << XML
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources><clear /><add key="local" value="$root/nupkg" /></packageSources>
  <config><add key="globalPackagesFolder" value="$work/.packages" /></config>
</configuration>
XML

cd "$work"
dotnet run --nologo -p:ShaderCrossNativeVersion="$version"
