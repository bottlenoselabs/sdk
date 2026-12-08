#!/usr/bin/env bash
# Checks the packages in nupkg/, packed as a release packs them, with every platform's native libraries and tools: each package is
# there, and has what it needs, such as its native libraries, licenses, assemblies and dependencies.
#
# Usage: src/cs/tests/Packages/check.sh <version>
#   Pack first, with every platform in lib/<runtime identifier>/ (CI downloads them; see ext/native-artifacts.sh):
#     RequireSdlNativeLibraries=true RequireTtfNativeLibraries=true RequireImGuiNativeLibraries=true RequireShaderCrossTools=true \
#       RequireMsdfAtlasGenTools=true RequireBc7EncTools=true RequireMeshOptimizerLibrary=true \
#       dotnet pack src/cs --configuration Release -p:PackageVersion=<version>
set -euo pipefail

version="${1:?Usage: src/cs/tests/Packages/check.sh <version>}"
root="$(cd "$(dirname "$0")/../../../.." && pwd)"
cd "$root"

rids="win-x64 win-arm64 osx-x64 osx-arm64 linux-x64 linux-arm64"

fail() {
    echo "$1" >&2
    exit 1
}

# The package's file, which must exist
package() {
    local file="nupkg/$1.$version.nupkg"
    [[ -f "$file" ]] || fail "Missing $file"
    echo "$file"
}

# The package's files and its .nuspec, read whole before they're searched: with pipefail, `unzip | grep -q` can fail when grep stops
# reading at the first match
files() {
    unzip -Z1 "$1"
}
nuspec() {
    unzip -p "$1" "*.nuspec"
}

# The package's dependencies, sorted, on one line: `<id> <id> `
dependencies() {
    local text
    text="$(nuspec "$1")"
    grep -o '<dependency id="[^"]*"' <<< "$text" | sed -E 's/<dependency id="([^"]*)"/\1/' | sort | tr '\n' ' '
}

# Every package a release has, each with its license, except the native ones, which only have code from others, with those licenses
for id in bottlenoselabs.Sdk.Library bottlenoselabs.Sdk.Tool bottlenoselabs.Sdk.Tests bottlenoselabs.Sdk.WebApi bottlenoselabs.Sdk.WebApp \
    bottlenoselabs.Sdk.GameApp bottlenoselabs.Templates bottlenoselabs.DnaEngine bottlenoselabs.DnaEngine.Editor bottlenoselabs.SDL \
    bottlenoselabs.SDL.Native bottlenoselabs.SDL.ShaderCross.Native bottlenoselabs.SDL.Ttf bottlenoselabs.Assetyard \
    bottlenoselabs.Assetyard.linux-x64 bottlenoselabs.Assetyard.Models3D.Blender bottlenoselabs.Assetyard.Shaders; do
    file="$(package "$id")"
    files="$(files "$file")"
    [[ "$id" == *.Native ]] || grep -qx "LICENSE" <<< "$files" || fail "$id is missing LICENSE"
done

# bottlenoselabs.SDL.Native: SDL for every platform, with its license and version
file="$(package bottlenoselabs.SDL.Native)"
files="$(files "$file")"
for pair in win-x64:SDL3.dll win-arm64:SDL3.dll osx-x64:libSDL3.dylib osx-arm64:libSDL3.dylib linux-x64:libSDL3.so linux-arm64:libSDL3.so; do
    grep -qx "runtimes/${pair%%:*}/native/${pair##*:}" <<< "$files" || fail "$file is missing runtimes/${pair%%:*}/native/${pair##*:}"
done
text="$(nuspec "$file")"
grep -q '<license type="expression">Zlib</license>' <<< "$text" || fail "$file should have the Zlib license"
grep -qx "SDL-LICENSE.txt" <<< "$files" || fail "$file is missing SDL-LICENSE.txt"
grep -qE "The native SDL [0-9]+\.[0-9]+\.[0-9]+ library" <<< "$text" || fail "$file should have SDL's version in its description"

# bottlenoselabs.SDL: only the bindings, with the types that all bindings share
file="$(package bottlenoselabs.SDL)"
files="$(files "$file")"
[[ "$(grep "^lib/.*\.dll$" <<< "$files")" == "lib/net11.0/SDL.dll" ]] || fail "$file should only have SDL.dll"
[[ "$(dependencies "$file")" == "bottlenoselabs.SDL.Native " ]] || fail "$file should depend on bottlenoselabs.SDL.Native only"

# bottlenoselabs.SDL.Ttf: the bindings and SDL_ttf for every platform, with the licenses of what's compiled into it
file="$(package bottlenoselabs.SDL.Ttf)"
files="$(files "$file")"
for pair in win-x64:SDL3_ttf.dll win-arm64:SDL3_ttf.dll osx-x64:libSDL3_ttf.dylib osx-arm64:libSDL3_ttf.dylib linux-x64:libSDL3_ttf.so linux-arm64:libSDL3_ttf.so; do
    grep -qx "runtimes/${pair%%:*}/native/${pair##*:}" <<< "$files" || fail "$file is missing runtimes/${pair%%:*}/native/${pair##*:}"
done
for license in LICENSE licenses/SDL_ttf.txt licenses/FreeType.txt licenses/HarfBuzz.txt licenses/PlutoSVG.txt licenses/PlutoVG.txt; do
    grep -qx "$license" <<< "$files" || fail "$file is missing $license"
done
[[ "$(dependencies "$file")" == "bottlenoselabs.SDL " ]] || fail "$file should depend on bottlenoselabs.SDL only"

# bottlenoselabs.DnaEngine: the engine's assemblies, its source generators, and ImGui for every platform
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
# The bindings of SDL and SDL_ttf are packages of their own, and the only ones it depends on
[[ "$(dependencies "$file")" == "bottlenoselabs.SDL bottlenoselabs.SDL.Ttf " ]] || fail "$file should depend on bottlenoselabs.SDL and bottlenoselabs.SDL.Ttf only"
grep -qx "analyzers/dotnet/cs/DnaEngine.SourceGenerators.dll" <<< "$files" || fail "$file is missing its source generators"
grep -qx "ImGui-LICENSE.txt" <<< "$files" || fail "$file is missing ImGui-LICENSE.txt"

# bottlenoselabs.DnaEngine.Editor: only the editor
file="$(package bottlenoselabs.DnaEngine.Editor)"
files="$(files "$file")"
[[ "$(grep "^lib/.*\.dll$" <<< "$files")" == "lib/net11.0/DnaEngine.Editor.dll" ]] || fail "$file should only have DnaEngine.Editor.dll"
[[ "$(dependencies "$file")" == "bottlenoselabs.DnaEngine " ]] || fail "$file should depend on bottlenoselabs.DnaEngine only"

# bottlenoselabs.SDL.ShaderCross.Native: SDL_shadercross for every platform, without SDL, which comes from bottlenoselabs.SDL.Native,
# so an app has one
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

# bottlenoselabs.Assetyard.Shaders: the library that shaders in C# use, with its analyzer
file="$(package bottlenoselabs.Assetyard.Shaders)"
files="$(files "$file")"
grep -qx "analyzers/dotnet/cs/Assetyard.Shaders.Analyzers.dll" <<< "$files" || fail "$file is missing its analyzer"

# bottlenoselabs.Assetyard.<runtime identifier>: the tool for each platform, with its own SDL_shadercross, msdf-atlas-gen, bc7enc and
# meshoptimizer, and their licenses
for rid in $rids; do
    file="$(package "bottlenoselabs.Assetyard.$rid")"
    files="$(files "$file")"
    exe=""; [[ "$rid" == win-* ]] && exe=".exe"
    grep -qx "tools/net11.0/$rid/shadercross/shadercross$exe" <<< "$files" || fail "$file is missing shadercross/shadercross$exe"
    licenses="DirectXShaderCompiler SDL SDL_shadercross SPIRV-Cross"
    # Not on Windows: DirectXShaderCompiler is Microsoft's build there, with one license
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
