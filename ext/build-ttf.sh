#!/usr/bin/env bash
# Builds SDL_ttf from the ext/SDL_ttf submodule into lib/<runtime identifier>/SDL_ttf/, with the file name .NET loads:
#   Windows: SDL3_ttf.dll   macOS: libSDL3_ttf.dylib   Linux: libSDL3_ttf.so
# FreeType, HarfBuzz, PlutoSVG and PlutoVG are compiled into it. SDL isn't: it loads the one next to it in a game's folder, from
# ext/build-sdl.sh. The licenses of what's in it are in lib/<runtime identifier>/SDL_ttf/licenses/.
#
# Usage: ext/build-ttf.sh [runtime identifier]
#   The runtime identifier defaults to this computer's, for example osx-arm64. Each operating system can only build for itself;
#   Windows and macOS can also build for their other CPU architecture (win-x64 and win-arm64, osx-x64 and osx-arm64).
#
# Needs: the submodules of ext/SDL and ext/SDL_ttf (see the error message below), CMake, and a C/C++ compiler: Visual Studio (Windows),
# Xcode command line tools (macOS), or GCC (Linux). On Linux, also patchelf.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
sdl_source_dir="$root/ext/SDL"
source_dir="$root/ext/SDL_ttf"

# The oldest macOS that .NET 11 supports; matches GameAppMinimumMacOSVersion
macos_minimum_version="15.0"

# HOST_RID, HOST_RID_OS: this computer's runtime identifier and its operating system part
# shellcheck source=src/bash/host-rid.sh
source "$root/src/bash/host-rid.sh"

rid="${1:-$HOST_RID}"
if [[ "${rid%%-*}" != "$HOST_RID_OS" ]]; then
    echo "Can't build $rid on this computer ($HOST_RID); build it on its own operating system" >&2
    exit 1
fi

if [[ ! -f "$sdl_source_dir/CMakeLists.txt" || ! -f "$source_dir/external/freetype/CMakeLists.txt" ]]; then
    echo "Submodules not found. Run:" >&2
    echo "  git submodule update --init --depth 1 ext/SDL" >&2
    echo "  git submodule update --init --recursive --depth 1 ext/SDL_ttf" >&2
    exit 1
fi
command -v cmake > /dev/null || { echo "CMake is not installed" >&2; exit 1; }
[[ "$HOST_RID_OS" != "linux" ]] || command -v patchelf > /dev/null || { echo "patchelf is not installed" >&2; exit 1; }

cmake_flags=(-D CMAKE_BUILD_TYPE=Release)
case "$rid" in
    win-x64) cmake_flags+=(-A x64) ;;
    win-arm64) cmake_flags+=(-A ARM64) ;;
    osx-x64) cmake_flags+=(-D CMAKE_OSX_ARCHITECTURES=x86_64 -D CMAKE_OSX_DEPLOYMENT_TARGET="$macos_minimum_version") ;;
    osx-arm64) cmake_flags+=(-D CMAKE_OSX_ARCHITECTURES=arm64 -D CMAKE_OSX_DEPLOYMENT_TARGET="$macos_minimum_version") ;;
    linux-x64 | linux-arm64) ;;
    *) echo "Unsupported runtime identifier: $rid" >&2; exit 1 ;;
esac

# HarfBuzz is C++. Players may not have the C++ runtime library, so it's part of SDL_ttf
ttf_flags=()
case "$rid" in
    win-*) ttf_flags+=(-D CMAKE_POLICY_DEFAULT_CMP0091=NEW -D CMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded) ;;
    linux-*) ttf_flags+=(-D "CMAKE_SHARED_LINKER_FLAGS=-static-libstdc++ -static-libgcc") ;;
esac

jobs="${BUILD_JOBS:-$(getconf _NPROCESSORS_ONLN 2> /dev/null || echo "${NUMBER_OF_PROCESSORS:-4}")}"

build_dir="$root/ext/.build/SDL_ttf-$rid"
install_dir="$build_dir/install"
output_dir="$root/lib/$rid/SDL_ttf"
licenses_dir="$output_dir/licenses"
rm -rf "$build_dir" "$output_dir"
mkdir -p "$licenses_dir"

# SDL, only to link to. Linux: no video or audio libraries needed
sdl_flags=(-D SDL_SHARED=ON -D SDL_STATIC=OFF -D SDL_TEST_LIBRARY=OFF -D SDL_TESTS=OFF -D SDL_EXAMPLES=OFF)
[[ "$rid" == linux-* ]] && sdl_flags+=(-D SDL_UNIX_CONSOLE_BUILD=ON)
cmake -S "$sdl_source_dir" -B "$build_dir/SDL" -D CMAKE_INSTALL_PREFIX="$install_dir" "${cmake_flags[@]}" "${sdl_flags[@]}"
cmake --build "$build_dir/SDL" --config Release --parallel "$jobs"
cmake --install "$build_dir/SDL" --config Release

echo "Building SDL_ttf $(git -C "$source_dir" describe --tags --always 2> /dev/null || echo "(unknown version)") for $rid"
cmake -S "$source_dir" -B "$build_dir/SDL_ttf" -D CMAKE_INSTALL_PREFIX="$install_dir" -D CMAKE_PREFIX_PATH="$install_dir" \
    "${cmake_flags[@]}" ${ttf_flags[@]+"${ttf_flags[@]}"} \
    -D BUILD_SHARED_LIBS=ON \
    -D SDLTTF_VENDORED=ON \
    -D SDLTTF_STRICT=ON \
    -D SDLTTF_SAMPLES=OFF
cmake --build "$build_dir/SDL_ttf" --config Release --parallel "$jobs"
cmake --install "$build_dir/SDL_ttf" --config Release

# Copy the library under the name .NET looks for with [LibraryImport("SDL3_ttf")], and make it load SDL by the name that
# ext/build-sdl.sh gives it, from the same folder
case "$rid" in
    win-*)
        file="$output_dir/SDL3_ttf.dll"
        cp -f "$install_dir/bin/SDL3_ttf.dll" "$file"
        if grep -qaiE 'VCRUNTIME140|MSVCP140' "$file"; then
            echo "$file needs the Visual C++ runtime, which players may not have" >&2
            exit 1
        fi
        ;;
    osx-*)
        file="$output_dir/libSDL3_ttf.dylib"
        cp -fL "$install_dir/lib/libSDL3_ttf.0.dylib" "$file"
        install_name_tool -id "@rpath/libSDL3_ttf.dylib" -change "@rpath/libSDL3.0.dylib" "@rpath/libSDL3.dylib" "$file"
        while read -r rpath; do
            install_name_tool -delete_rpath "$rpath" "$file"
        done < <(otool -l "$file" | awk '/cmd LC_RPATH/ { getline; getline; print $2 }' | sort -u)
        install_name_tool -add_rpath "@loader_path" "$file"
        # Changing load commands breaks the signature; re-sign so the library can go inside a signed .app bundle
        codesign --force --sign - "$file"
        ;;
    linux-*)
        file="$output_dir/libSDL3_ttf.so"
        cp -fL "$install_dir/lib/libSDL3_ttf.so.0" "$file"
        # One change for each run of patchelf: older versions, such as Ubuntu 22.04's, mix up the names when they make several at once
        patchelf --set-soname libSDL3_ttf.so "$file"
        patchelf --replace-needed libSDL3.so.0 libSDL3.so "$file"
        # shellcheck disable=SC2016 # $ORIGIN is for the dynamic loader, not the shell
        patchelf --set-rpath '$ORIGIN' "$file"
        dynamic="$(readelf -d "$file")"
        echo "$dynamic"
        # shellcheck disable=SC2016 # $ORIGIN is the text that readelf prints
        for expected in '\(SONAME\).*\[libSDL3_ttf\.so\]' '\(NEEDED\).*\[libSDL3\.so\]' '\((RUNPATH|RPATH)\).*\[\$ORIGIN\]'; do
            grep -qE "$expected" <<< "$dynamic" || { echo "$file should have $expected" >&2; exit 1; }
        done
        if grep -E 'NEEDED.*(libstdc\+\+|libSDL3\.so\.)' <<< "$dynamic"; then
            echo "$file needs a library that players may not have, or SDL by a name that bottlenoselabs.SDL.Native doesn't have" >&2
            exit 1
        fi
        ;;
esac

# The licenses of everything in the library. FreeType's are its own, and those of files from others that it names in LICENSE.TXT
external_dir="$source_dir/external"
cp -f "$source_dir/LICENSE.txt" "$licenses_dir/SDL_ttf.txt"
cp -f "$external_dir/harfbuzz/COPYING" "$licenses_dir/HarfBuzz.txt"
cp -f "$external_dir/plutosvg/LICENSE" "$licenses_dir/PlutoSVG.txt"
cp -f "$external_dir/plutovg/LICENSE" "$licenses_dir/PlutoVG.txt"
{
    cat "$external_dir/freetype/docs/FTL.TXT"
    for name in src/bdf/README src/pcf/README src/gzip/zlib.h; do
        printf '\n\n---- %s ----\n\n' "$name"
        # Of zlib.h, only the comment at the top has the license
        if [[ "$name" == *.h ]]; then sed '/\*\//q' "$external_dir/freetype/$name"; else cat "$external_dir/freetype/$name"; fi
    done
} > "$licenses_dir/FreeType.txt"

echo "Built: $file"
