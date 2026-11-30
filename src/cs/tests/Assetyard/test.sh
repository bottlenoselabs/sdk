#!/usr/bin/env bash
# Installs Assetyard from the packages in nupkg/ (packed with `dotnet pack src/cs`), the way a game repository does, then builds
# the shaders in AssetSources/ and checks the output. Also checks that a broken shader fails with its file and line.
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
cp -R AssetSources "$work/"

# Install as a game repository would, from the local feed only, into a NuGet cache of its own
cat > "$work/nuget.config" << XML
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources><clear /><add key="local" value="$root/nupkg" /></packageSources>
  <config><add key="globalPackagesFolder" value="$work/.packages" /></config>
</configuration>
XML
cd "$work"
dotnet new tool-manifest > /dev/null
dotnet tool install bottlenoselabs.Assetyard --version "$version"
echo "Installed: $(ls .packages | tr '\n' ' ')"

dotnet assetyard build
for shader in Sprite.vert Sprite.frag Particles.comp; do
    for extension in spv msl dxil json; do
        [[ -s "Assets/Shaders/$shader.$extension" ]] || { echo "Missing or empty: Assets/Shaders/$shader.$extension" >&2; exit 1; }
    done
done
grep -q '"samplers": 1' Assets/Shaders/Sprite.frag.json || { echo "Sprite.frag.json should have one sampler" >&2; exit 1; }
grep -q '"threadcount_x": 64' Assets/Shaders/Particles.comp.json || { echo "Particles.comp.json should have 64 threads" >&2; exit 1; }
# The include's tint is in the Metal shader
grep -q "0.5" Assets/Shaders/Sprite.frag.msl || { echo "Sprite.frag.msl doesn't use Colors.hlsli" >&2; exit 1; }
if find Assets -name "*.assetyard-tmp" | grep -q .; then
    echo "Temporary files left in Assets/" >&2
    exit 1
fi

# A broken shader: exit code 1, an error with its path and line, and the other shaders still built
printf 'float4 main() : SV_Target0\n{\n    return undefinedThing;\n}\n' > AssetSources/Shaders/Broken.frag.hlsl
if dotnet assetyard build > build.log 2>&1; then
    echo "A broken shader built without an error" >&2
    exit 1
fi
grep -q "AssetSources/Shaders/Broken.frag.hlsl:3:12: error: use of undeclared identifier 'undefinedThing'" build.log ||
    { echo "Unexpected error output:" >&2; cat build.log >&2; exit 1; }
[[ ! -e Assets/Shaders/Broken.frag.spv ]] || { echo "A broken shader has output" >&2; exit 1; }

echo "Assetyard $version works"
