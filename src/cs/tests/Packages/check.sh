#!/usr/bin/env bash
set -euo pipefail

version="${1:?Usage: src/cs/tests/Packages/check.sh <version>}"
root="$(cd "$(dirname "$0")/../../../.." && pwd)"
cd "$root"

rids="win-x64 win-arm64 osx-x64 osx-arm64 linux-x64 linux-arm64"

fail() {
    echo "$1" >&2
    exit 1
}

package() {
    local file="nupkg/$1.$version.nupkg"
    [[ -f "$file" ]] || fail "Missing $file"
    echo "$file"
}

files() {
    unzip -Z1 "$1"
}
nuspec() {
    unzip -p "$1" "*.nuspec"
}

dependencies() {
    local text
    text="$(nuspec "$1")"
    grep -o '<dependency id="[^"]*"' <<< "$text" | sed -E 's/<dependency id="([^"]*)"/\1/' | LC_ALL=C sort | tr '\n' ' '
}

for id in bottlenoselabs.Sdk.Library bottlenoselabs.Sdk.Tool bottlenoselabs.Sdk.Tests bottlenoselabs.Sdk.WebApi bottlenoselabs.Sdk.WebApp \
    bottlenoselabs.Sdk.Game bottlenoselabs.Templates bottlenoselabs.Sdk.Game.Dna.Framework bottlenoselabs.DnaEngine bottlenoselabs.DnaEngine.Editor bottlenoselabs.SDL \
    bottlenoselabs.SDL.Native bottlenoselabs.SDL.ShaderCross.Native bottlenoselabs.SDL.Ttf bottlenoselabs.Assetyard \
    bottlenoselabs.Assetyard.linux-x64 bottlenoselabs.Assetyard.Models3D.Blender bottlenoselabs.Assetyard.Shaders; do
    file="$(package "$id")"
    files="$(files "$file")"
    [[ "$id" == *.Native ]] || grep -qx "LICENSE" <<< "$files" || fail "$id is missing LICENSE"
done

file="$(package bottlenoselabs.SDL.Native)"
files="$(files "$file")"
for pair in win-x64:SDL3.dll win-arm64:SDL3.dll osx-x64:libSDL3.dylib osx-arm64:libSDL3.dylib linux-x64:libSDL3.so linux-arm64:libSDL3.so; do
    grep -qx "runtimes/${pair%%:*}/native/${pair##*:}" <<< "$files" || fail "$file is missing runtimes/${pair%%:*}/native/${pair##*:}"
done
text="$(nuspec "$file")"
grep -q '<license type="expression">Zlib</license>' <<< "$text" || fail "$file should have the Zlib license"
grep -qx "SDL-LICENSE.txt" <<< "$files" || fail "$file is missing SDL-LICENSE.txt"
grep -qE "The native SDL [0-9]+\.[0-9]+\.[0-9]+ library" <<< "$text" || fail "$file should have SDL's version in its description"

file="$(package bottlenoselabs.SDL)"
files="$(files "$file")"
[[ "$(grep "^lib/.*\.dll$" <<< "$files")" == "lib/net11.0/SDL.dll" ]] || fail "$file should only have SDL.dll"
[[ "$(dependencies "$file")" == "bottlenoselabs.SDL.Native " ]] || fail "$file should depend on bottlenoselabs.SDL.Native only"

file="$(package bottlenoselabs.SDL.Ttf)"
files="$(files "$file")"
for pair in win-x64:SDL3_ttf.dll win-arm64:SDL3_ttf.dll osx-x64:libSDL3_ttf.dylib osx-arm64:libSDL3_ttf.dylib linux-x64:libSDL3_ttf.so linux-arm64:libSDL3_ttf.so; do
    grep -qx "runtimes/${pair%%:*}/native/${pair##*:}" <<< "$files" || fail "$file is missing runtimes/${pair%%:*}/native/${pair##*:}"
done
for license in LICENSE licenses/SDL_ttf.txt licenses/FreeType.txt licenses/HarfBuzz.txt licenses/PlutoSVG.txt licenses/PlutoVG.txt; do
    grep -qx "$license" <<< "$files" || fail "$file is missing $license"
done
[[ "$(dependencies "$file")" == "bottlenoselabs.SDL " ]] || fail "$file should depend on bottlenoselabs.SDL only"

file="$(package bottlenoselabs.Sdk.Game)"
files="$(files "$file")"
grep -qx "content/CodeAnalysis/Analyzers/Sdk.Game.Analyzers.dll" <<< "$files" || fail "$file is missing the game code rules"

file="$(package bottlenoselabs.Sdk.Game.Dna.Framework)"
files="$(files "$file")"
[[ "$(grep "^lib/.*\.dll$" <<< "$files")" == "lib/net11.0/Sdk.Game.Dna.Framework.dll" ]] || fail "$file should only have Sdk.Game.Dna.Framework.dll"
grep -qx "analyzers/dotnet/cs/Sdk.Game.Dna.Framework.Generators.dll" <<< "$files" || fail "$file is missing its source generator"
grep -q "Sdk.Game.Analyzers" <<< "$files" && fail "$file should leave the game code rules to bottlenoselabs.Sdk.Game"
grep -qx "buildTransitive/bottlenoselabs.Sdk.Game.Dna.Framework.targets" <<< "$files" || fail "$file is missing its build targets"

file="$(package bottlenoselabs.DnaEngine)"
files="$(files "$file")"
for pair in win-x64:dcimgui.dll win-arm64:dcimgui.dll osx-x64:libdcimgui.dylib osx-arm64:libdcimgui.dylib linux-x64:libdcimgui.so linux-arm64:libdcimgui.so; do
    grep -qx "runtimes/${pair%%:*}/native/${pair##*:}" <<< "$files" || fail "$file is missing runtimes/${pair%%:*}/native/${pair##*:}"
done
for assembly in DnaEngine DnaEngine.Text DnaEngine.UI DnaEngine.ImGui DnaEngine.Models3D.Gltf DnaEngine.Testing ImGui; do
    for library in "lib/net11.0/$assembly.dll" "lib/net11.0/$assembly.xml"; do
        grep -qxF "$library" <<< "$files" || fail "$file is missing $library"
    done
done
[[ "$(grep -c "^lib/.*\.dll$" <<< "$files")" == "7" ]] || fail "$file should have 7 assemblies"
[[ "$(dependencies "$file")" == "bottlenoselabs.SDL bottlenoselabs.SDL.Ttf bottlenoselabs.Sdk.Game.Dna.Framework " ]] || fail "$file should depend on bottlenoselabs.SDL, bottlenoselabs.SDL.Ttf and bottlenoselabs.Sdk.Game.Dna.Framework only"
grep -qx "analyzers/dotnet/cs/DnaEngine.SourceGenerators.dll" <<< "$files" || fail "$file is missing its source generators"
grep -qx "ImGui-LICENSE.txt" <<< "$files" || fail "$file is missing ImGui-LICENSE.txt"

file="$(package bottlenoselabs.DnaEngine.Editor)"
files="$(files "$file")"
[[ "$(grep "^lib/.*\.dll$" <<< "$files")" == "lib/net11.0/DnaEngine.Editor.dll" ]] || fail "$file should only have DnaEngine.Editor.dll"
[[ "$(dependencies "$file")" == "bottlenoselabs.DnaEngine " ]] || fail "$file should depend on bottlenoselabs.DnaEngine only"

file="$(package bottlenoselabs.SDL.ShaderCross.Native)"
files="$(files "$file")"
for triple in win-x64:SDL3_shadercross.dll:SDL3.dll win-arm64:SDL3_shadercross.dll:SDL3.dll \
    osx-x64:libSDL3_shadercross.dylib:libSDL3.dylib osx-arm64:libSDL3_shadercross.dylib:libSDL3.dylib \
    linux-x64:libSDL3_shadercross.so:libSDL3.so linux-arm64:libSDL3_shadercross.so:libSDL3.so; do
    IFS=: read -r rid library sdl <<< "$triple"
    grep -qx "runtimes/$rid/native/$library" <<< "$files" || fail "$file is missing runtimes/$rid/native/$library"
    ! grep -qx "runtimes/$rid/native/$sdl" <<< "$files" || fail "$file should not have runtimes/$rid/native/$sdl"
done
[[ "$(dependencies "$file")" == *"bottlenoselabs.SDL.Native "* ]] || fail "$file should depend on bottlenoselabs.SDL.Native"
for license in DirectXShaderCompiler SDL_shadercross SPIRV-Cross SPIRV-Tools SPIRV-Headers DirectX-Headers; do
    grep -qx "licenses/$license.txt" <<< "$files" || fail "$file is missing the license of $license"
done

file="$(package bottlenoselabs.Assetyard.Shaders)"
files="$(files "$file")"
grep -qx "analyzers/dotnet/cs/Assetyard.Shaders.Analyzers.dll" <<< "$files" || fail "$file is missing its analyzer"

for rid in $rids; do
    file="$(package "bottlenoselabs.Assetyard.$rid")"
    files="$(files "$file")"
    exe=""; [[ "$rid" == win-* ]] && exe=".exe"
    grep -qx "tools/net11.0/$rid/shadercross/shadercross$exe" <<< "$files" || fail "$file is missing shadercross/shadercross$exe"
    licenses="DirectXShaderCompiler SDL SDL_shadercross SPIRV-Cross"
    [[ "$rid" == win-* ]] || licenses+=" SPIRV-Tools SPIRV-Headers DirectX-Headers"
    for license in $licenses; do
        grep -qx "tools/net11.0/$rid/shadercross/licenses/$license.txt" <<< "$files" || fail "$file is missing the license of $license"
    done
    grep -qx "tools/net11.0/$rid/msdf-atlas-gen/msdf-atlas-gen$exe" <<< "$files" || fail "$file is missing msdf-atlas-gen/msdf-atlas-gen$exe"
    for license in msdf-atlas-gen msdfgen FreeType; do
        grep -qx "tools/net11.0/$rid/msdf-atlas-gen/licenses/$license.txt" <<< "$files" || fail "$file is missing the license of $license"
    done
    grep -qx "tools/net11.0/$rid/bc7enc/bc7enc$exe" <<< "$files" || fail "$file is missing bc7enc/bc7enc$exe"
    for license in bc7enc_rdo LodePNG miniz; do
        grep -qx "tools/net11.0/$rid/bc7enc/licenses/$license.txt" <<< "$files" || fail "$file is missing the license of $license"
    done
    case "$rid" in
        win-*) meshoptimizer="meshoptimizer.dll" ;;
        osx-*) meshoptimizer="libmeshoptimizer.dylib" ;;
        *) meshoptimizer="libmeshoptimizer.so" ;;
    esac
    grep -qx "tools/net11.0/$rid/meshoptimizer/$meshoptimizer" <<< "$files" || fail "$file is missing meshoptimizer/$meshoptimizer"
    grep -qx "tools/net11.0/$rid/meshoptimizer/licenses/meshoptimizer.txt" <<< "$files" || fail "$file is missing the license of meshoptimizer"
    grep -qx "tools/net11.0/$rid/Licenses/Roslyn.txt" <<< "$files" || fail "$file is missing the license of Roslyn"
    grep -qx "LICENSE" <<< "$files" || fail "$file is missing LICENSE"
done

for file in nupkg/*."$version".nupkg; do
    echo "$file: $(du -h "$file" | cut -f1)"
done
echo "The packages have what they need."
