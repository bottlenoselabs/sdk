#!/usr/bin/env bash
# Installs Assetyard from the packages in nupkg/ (packed with `dotnet pack src/cs`), the way a game repository does, then cooks
# Assets/Raw into Assets/Cooked and checks it: shaders, and a file copied as it is. Also checks that a broken shader fails with
# its file and line.
#
# Usage: src/cs/tests/Assetyard/test.sh
#   Needs this computer's SDL_shadercross in lib/shadercross/ when packing: ext/build-shadercross.sh (CI downloads it).
set -euo pipefail
cd "$(dirname "$0")"
root="$(cd ../../../.. && pwd)"

package="$(find "$root/nupkg" -maxdepth 1 -name "bottlenoselabs.Assetyard.[0-9]*.nupkg" | head -n 1)"
[[ -n "$package" ]] || { echo "No bottlenoselabs.Assetyard package in nupkg/; run: dotnet pack src/cs" >&2; exit 1; }
version="$(basename "$package" .nupkg)"
version="${version#bottlenoselabs.Assetyard.}"

work="$(cd "$(mktemp -d)" && pwd -P)"
trap 'rm -rf "$work"' EXIT
cp -R Assets "$work/"
# NuGet's cache for this test: always the same folder, emptied first. The .NET CLI remembers, per user, the first path it saw
# for each local tool version, so a temporary folder would leave it pointing at a deleted one on the next run
packages="$(pwd -P)/.packages"
rm -rf "$packages"
# nuget.config needs native paths on Windows (Git Bash's `pwd -W`)
packages_native="$(cd "$(dirname "$packages")" && (pwd -W 2>/dev/null || pwd))/.packages"
feed_native="$(cd "$root/nupkg" && (pwd -W 2>/dev/null || pwd))"

# Install as a game repository would, from the local feed only, into a NuGet cache of its own
cat > "$work/nuget.config" << XML
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources><clear /><add key="local" value="$feed_native" /></packageSources>
  <config><add key="globalPackagesFolder" value="$packages_native" /></config>
</configuration>
XML
cd "$work"
dotnet new tool-manifest > /dev/null
dotnet tool install bottlenoselabs.Assetyard --version "$version"
echo "Installed: $(ls "$packages" | tr '\n' ' ')"

dotnet assetyard cook
cooked=Assets/Cooked
for shader in Sprite.vert Sprite.frag Particles.comp; do
    for extension in spv msl dxil json; do
        [[ -s "$cooked/Shaders/$shader.$extension" ]] || { echo "Missing or empty: $cooked/Shaders/$shader.$extension" >&2; exit 1; }
    done
done
grep -q '"samplers": 1' "$cooked/Shaders/Sprite.frag.json" || { echo "Sprite.frag.json should have one sampler" >&2; exit 1; }
grep -q '"threadcount_x": 64' "$cooked/Shaders/Particles.comp.json" || { echo "Particles.comp.json should have 64 threads" >&2; exit 1; }
# The include's tint is in the Metal shader, and the include itself isn't cooked
grep -q "0.5" "$cooked/Shaders/Sprite.frag.msl" || { echo "Sprite.frag.msl doesn't use Colors.hlsli" >&2; exit 1; }
[[ ! -e "$cooked/Shaders/Colors.hlsli" ]] || { echo "The include was cooked" >&2; exit 1; }
# A file with no cooker is copied as it is
cmp -s Assets/Raw/Data/Level1.json "$cooked/Data/Level1.json" || { echo "Data/Level1.json wasn't copied as it is" >&2; exit 1; }
if find Assets -name "*.assetyard-tmp" | grep -q .; then
    echo "Temporary files left in Assets/" >&2
    exit 1
fi

# A broken shader: exit code 1, an error with its path and line, and no cooked files for it
printf 'float4 main() : SV_Target0\n{\n    return undefinedThing;\n}\n' > Assets/Raw/Shaders/Broken.frag.hlsl
if dotnet assetyard cook > cook.log 2>&1; then
    echo "A broken shader cooked without an error" >&2
    exit 1
fi
# The path in Windows' form on Windows (Assets\Raw\...), so only the file name, line and column are checked
grep -q "Broken.frag.hlsl:3:12: error: use of undeclared identifier 'undefinedThing'" cook.log ||
    { echo "Unexpected error output:" >&2; cat cook.log >&2; exit 1; }
[[ ! -e "$cooked/Shaders/Broken.frag.spv" ]] || { echo "A broken shader was cooked" >&2; exit 1; }

echo "Assetyard $version works"
