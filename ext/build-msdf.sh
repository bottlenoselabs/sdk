#!/usr/bin/env bash
# Builds the msdf-atlas-gen command line tool from the ext/msdf-atlas-gen submodule into lib/<runtime identifier>/msdf-atlas-gen/.
# Assetyard runs it to cook fonts: it draws each glyph as a multi-channel signed distance field (MSDF), into one atlas image.
# FreeType, from the ext/SDL_ttf submodule, and the C++ runtime are compiled into it, so it's one file that needs nothing else. The
# licenses of what's in it are in lib/<runtime identifier>/msdf-atlas-gen/licenses/.
#
# Usage: ext/build-msdf.sh [runtime identifier]
#   The runtime identifier defaults to this computer's, for example osx-arm64. Each operating system can only build for itself;
#   Windows and macOS can also build for their other CPU architecture (win-x64 and win-arm64, osx-x64 and osx-arm64).
#
# Left out: Skia, vcpkg, libpng and Artery Font. Without Skia, msdf-atlas-gen can't merge overlapping outlines before it draws a
# glyph, so where two outlines of one glyph overlap, its MSDF can have small flaws. Assetyard finds those glyphs and uses their
# single-channel distance instead (FontCooker.cs).
#
# Needs: the submodules of ext/msdf-atlas-gen and ext/SDL_ttf (see the error message below), CMake, and a C/C++ compiler: Visual
# Studio (Windows), Xcode command line tools (macOS), or GCC (Linux).
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
source_dir="$root/ext/msdf-atlas-gen"
freetype_source_dir="$root/ext/SDL_ttf/external/freetype"

# The oldest macOS that .NET 11 supports; matches ext/build-sdl.sh
macos_minimum_version="15.0"

# HOST_RID, HOST_RID_OS: this computer's runtime identifier and its operating system part
# shellcheck source=src/bash/host-rid.sh
source "$root/src/bash/host-rid.sh"

rid="${1:-$HOST_RID}"
if [[ "${rid%%-*}" != "$HOST_RID_OS" ]]; then
    echo "Can't build $rid on this computer ($HOST_RID); build it on its own operating system" >&2
    exit 1
fi

if [[ ! -f "$source_dir/msdfgen/CMakeLists.txt" || ! -f "$freetype_source_dir/CMakeLists.txt" ]]; then
    echo "Submodules not found. Run:" >&2
    echo "  git submodule update --init --depth 1 ext/msdf-atlas-gen ext/SDL_ttf" >&2
    echo "  git -C ext/msdf-atlas-gen submodule update --init --depth 1 msdfgen" >&2
    echo "  git -C ext/SDL_ttf submodule update --init --depth 1 external/freetype" >&2
    exit 1
fi
command -v cmake > /dev/null || { echo "CMake is not installed" >&2; exit 1; }

cmake_flags=(-D CMAKE_BUILD_TYPE=Release)
case "$rid" in
    win-x64) cmake_flags+=(-A x64) ;;
    win-arm64) cmake_flags+=(-A ARM64) ;;
    osx-x64) cmake_flags+=(-D CMAKE_OSX_ARCHITECTURES=x86_64 -D CMAKE_OSX_DEPLOYMENT_TARGET="$macos_minimum_version") ;;
    osx-arm64) cmake_flags+=(-D CMAKE_OSX_ARCHITECTURES=arm64 -D CMAKE_OSX_DEPLOYMENT_TARGET="$macos_minimum_version") ;;
    linux-x64 | linux-arm64) ;;
    *) echo "Unsupported runtime identifier: $rid" >&2; exit 1 ;;
esac
# The C++ runtime is part of the tool, so it runs on computers without Visual C++'s, or with an older libstdc++
case "$rid" in
    win-*) cmake_flags+=(-D CMAKE_POLICY_DEFAULT_CMP0091=NEW -D CMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded) ;;
    linux-*) cmake_flags+=(-D "CMAKE_EXE_LINKER_FLAGS=-static-libstdc++ -static-libgcc") ;;
esac

jobs="${BUILD_JOBS:-$(getconf _NPROCESSORS_ONLN 2> /dev/null || echo "${NUMBER_OF_PROCESSORS:-4}")}"

build_dir="$root/ext/.build/msdf-atlas-gen-$rid"
install_dir="$build_dir/install"
output_dir="$root/lib/$rid/msdf-atlas-gen"
rm -rf "$build_dir" "$output_dir"
mkdir -p "$output_dir/licenses"

# FreeType, as a static library, to read fonts. Only what reading outlines needs: no PNG, Brotli or bzip2 (compressed fonts), and no
# HarfBuzz
cmake -S "$freetype_source_dir" -B "$build_dir/freetype" -D CMAKE_INSTALL_PREFIX="$install_dir" "${cmake_flags[@]}" \
    -D BUILD_SHARED_LIBS=OFF \
    -D FT_DISABLE_ZLIB=ON \
    -D FT_DISABLE_BZIP2=ON \
    -D FT_DISABLE_PNG=ON \
    -D FT_DISABLE_HARFBUZZ=ON \
    -D FT_DISABLE_BROTLI=ON
cmake --build "$build_dir/freetype" --config Release --parallel "$jobs"
cmake --install "$build_dir/freetype" --config Release

# C++17: v1.4 doesn't compile as C++11 with Clang (an ambiguous conversion in main.cpp, fixed upstream after v1.4)
echo "Building msdf-atlas-gen $(git -C "$source_dir" describe --tags --always 2> /dev/null || echo "(unknown version)") for $rid"
cmake -S "$source_dir" -B "$build_dir/msdf-atlas-gen" -D CMAKE_PREFIX_PATH="$install_dir" "${cmake_flags[@]}" \
    -D CMAKE_CXX_STANDARD=17 \
    -D MSDF_ATLAS_USE_VCPKG=OFF \
    -D MSDF_ATLAS_USE_SKIA=OFF \
    -D MSDF_ATLAS_NO_ARTERY_FONT=ON \
    -D MSDF_ATLAS_DYNAMIC_RUNTIME=OFF \
    -D MSDFGEN_DISABLE_PNG=ON \
    -D MSDFGEN_DISABLE_SVG=ON \
    -D BUILD_SHARED_LIBS=OFF
cmake --build "$build_dir/msdf-atlas-gen" --config Release --parallel "$jobs"

case "$rid" in
    win-*)
        file="$output_dir/msdf-atlas-gen.exe"
        cp -f "$(find "$build_dir/msdf-atlas-gen" -name msdf-atlas-gen.exe -path '*Release*' | head -n 1)" "$file"
        if grep -qaiE 'VCRUNTIME140|MSVCP140' "$file"; then
            echo "$file needs the Visual C++ runtime, which may not be installed" >&2
            exit 1
        fi
        ;;
    osx-*)
        file="$output_dir/msdf-atlas-gen"
        cp -f "$build_dir/msdf-atlas-gen/bin/msdf-atlas-gen" "$file"
        libraries="$(otool -L "$file" | tail -n +2)"
        echo "$libraries"
        if grep -vE '/usr/lib/(libc\+\+|libSystem)\.' <<< "$libraries"; then
            echo "$file needs a library that isn't part of macOS" >&2
            exit 1
        fi
        ;;
    linux-*)
        file="$output_dir/msdf-atlas-gen"
        cp -f "$build_dir/msdf-atlas-gen/bin/msdf-atlas-gen" "$file"
        dynamic="$(readelf -d "$file")"
        echo "$dynamic"
        if grep -E 'NEEDED.*(libstdc\+\+|libgcc_s|libfreetype)' <<< "$dynamic"; then
            echo "$file needs a library that may not be installed" >&2
            exit 1
        fi
        ;;
esac

# The licenses of everything in the tool. FreeType's are its own, and those of files from others that it names in LICENSE.TXT
cp -f "$source_dir/LICENSE.txt" "$output_dir/licenses/msdf-atlas-gen.txt"
cp -f "$source_dir/msdfgen/LICENSE.txt" "$output_dir/licenses/msdfgen.txt"
{
    cat "$freetype_source_dir/docs/FTL.TXT"
    for name in src/bdf/README src/pcf/README src/gzip/zlib.h; do
        printf '\n\n---- %s ----\n\n' "$name"
        # Of zlib.h, only the comment at the top has the license
        if [[ "$name" == *.h ]]; then sed '/\*\//q' "$freetype_source_dir/$name"; else cat "$freetype_source_dir/$name"; fi
    done
} > "$output_dir/licenses/FreeType.txt"

"$file" -version 2> /dev/null | head -n 1 || true
echo "Built: $file"
