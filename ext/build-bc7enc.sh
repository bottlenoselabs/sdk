#!/usr/bin/env bash
# Builds bc7enc, the command line tool of the ext/bc7enc_rdo submodule, into lib/<runtime identifier>/bc7enc/. Assetyard runs it to cook
# images into textures that GPUs read compressed: BC7 for colors, BC5 for normal maps and BC4 for one value per pixel. It's built with
# ext/bc7enc/CMakeLists.txt, without OpenMP (see there), and the C++ runtime is compiled into it, so it's one file that needs nothing
# else. The licenses of what's in it are in lib/<runtime identifier>/bc7enc/licenses/.
#
# Usage: ext/build-bc7enc.sh [runtime identifier]
#   The runtime identifier defaults to this computer's, for example osx-arm64. Each operating system can only build for itself;
#   Windows and macOS can also build for their other CPU architecture (win-x64 and win-arm64, osx-x64 and osx-arm64).
#
# Needs: the ext/bc7enc_rdo submodule (see the error message below), CMake, and a C++ compiler: Visual Studio (Windows), Xcode command
# line tools (macOS), or GCC (Linux).
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
source_dir="$root/ext/bc7enc_rdo"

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

if [[ ! -f "$source_dir/rdo_bc_encoder.cpp" ]]; then
    echo "bc7enc_rdo's source not found in ext/bc7enc_rdo; run: git submodule update --init --depth 1 ext/bc7enc_rdo" >&2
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
    win-*) cmake_flags+=(-D CMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded) ;;
    linux-*) cmake_flags+=(-D "CMAKE_EXE_LINKER_FLAGS=-static-libstdc++ -static-libgcc") ;;
esac

jobs="${BUILD_JOBS:-$(getconf _NPROCESSORS_ONLN 2> /dev/null || echo "${NUMBER_OF_PROCESSORS:-4}")}"

build_dir="$root/ext/.build/bc7enc-$rid"
output_dir="$root/lib/$rid/bc7enc"
rm -rf "$build_dir" "$output_dir"
mkdir -p "$output_dir/licenses"

echo "Building bc7enc from bc7enc_rdo $(git -C "$source_dir" rev-parse --short HEAD 2> /dev/null || echo "(unknown version)") for $rid"
cmake -S "$root/ext/bc7enc" -B "$build_dir" "${cmake_flags[@]}"
cmake --build "$build_dir" --config Release --parallel "$jobs"

case "$rid" in
    win-*)
        file="$output_dir/bc7enc.exe"
        cp -f "$(find "$build_dir" -name bc7enc.exe -path '*Release*' | head -n 1)" "$file"
        if grep -qaiE 'VCRUNTIME140|MSVCP140|VCOMP140' "$file"; then
            echo "$file needs the Visual C++ runtime, which may not be installed" >&2
            exit 1
        fi
        ;;
    osx-*)
        file="$output_dir/bc7enc"
        cp -f "$build_dir/bc7enc" "$file"
        libraries="$(otool -L "$file" | tail -n +2)"
        echo "$libraries"
        if grep -vE '/usr/lib/(libc\+\+|libSystem)\.' <<< "$libraries"; then
            echo "$file needs a library that isn't part of macOS" >&2
            exit 1
        fi
        ;;
    linux-*)
        file="$output_dir/bc7enc"
        cp -f "$build_dir/bc7enc" "$file"
        dynamic="$(readelf -d "$file")"
        echo "$dynamic"
        if grep -E 'NEEDED.*(libstdc\+\+|libgcc_s|libgomp)' <<< "$dynamic"; then
            echo "$file needs a library that may not be installed" >&2
            exit 1
        fi
        ;;
esac

# The licenses of everything in the tool. bc7enc_rdo's LICENSE names LodePNG's, which is at the top of lodepng.h. miniz.h says at its
# top that it's under the Apache License 2.0, whose text is in ext/bc7enc
cp -f "$source_dir/LICENSE" "$output_dir/licenses/bc7enc_rdo.txt"
sed '/\*\//q' "$source_dir/lodepng.h" > "$output_dir/licenses/LodePNG.txt"
{
    sed '/\*\//q' "$source_dir/miniz.h"
    printf '\n\n'
    cat "$root/ext/bc7enc/Apache-2.0.txt"
} > "$output_dir/licenses/miniz.txt"

echo "Built: $file"
