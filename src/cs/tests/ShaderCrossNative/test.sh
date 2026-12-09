#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
root="$(cd ../../../.. && pwd)"

package="$(find "$root/nupkg" -maxdepth 1 -name "bottlenoselabs.SDL.ShaderCross.Native.[0-9]*.nupkg" | head -n 1)"
[[ -n "$package" ]] || { echo "No bottlenoselabs.SDL.ShaderCross.Native package in nupkg/; run: dotnet pack src/cs/production/Bindings/SDL.ShaderCross.Native" >&2; exit 1; }
version="$(basename "$package" .nupkg)"
version="${version#bottlenoselabs.SDL.ShaderCross.Native.}"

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
