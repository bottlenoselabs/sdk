#!/usr/bin/env bash
# Builds meshoptimizer, the library of the ext/meshoptimizer submodule, into lib/<runtime identifier>/meshoptimizer/. Assetyard calls it
# to cook models: it orders each mesh's triangles and vertices for the GPU, makes levels of detail, and compresses the meshes. It's built
# with meshoptimizer's own CMake file, as one shared library with the C++ runtime compiled into it, so it needs nothing else. Its
# license is in lib/<runtime identifier>/meshoptimizer/licenses/.
#
# Usage: ext/build-meshoptimizer.sh [runtime identifier]
#   The runtime identifier defaults to this computer's, for example osx-arm64. Each operating system can only build for itself;
#   Windows and macOS can also build for their other CPU architecture (win-x64 and win-arm64, osx-x64 and osx-arm64).
#
# Needs: the ext/meshoptimizer submodule (see the error message below), CMake, and a C++ compiler: Visual Studio (Windows), Xcode
# command line tools (macOS), or GCC (Linux).
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
source_dir="$root/ext/meshoptimizer"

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

if [[ ! -f "$source_dir/src/meshoptimizer.h" ]]; then
    echo "meshoptimizer's source not found in ext/meshoptimizer; run: git submodule update --init --depth 1 ext/meshoptimizer" >&2
    exit 1
fi
command -v cmake > /dev/null || { echo "CMake is not installed" >&2; exit 1; }

# A shared library, exporting only the functions that meshoptimizer keeps stable, and not installed anywhere
cmake_flags=(
    -D CMAKE_BUILD_TYPE=Release
    -D MESHOPT_BUILD_SHARED_LIBS=ON
    -D MESHOPT_STABLE_EXPORTS=ON
    -D MESHOPT_INSTALL=OFF
)
case "$rid" in
    win-x64) cmake_flags+=(-A x64) ;;
    win-arm64) cmake_flags+=(-A ARM64) ;;
    osx-x64) cmake_flags+=(-D CMAKE_OSX_ARCHITECTURES=x86_64 -D CMAKE_OSX_DEPLOYMENT_TARGET="$macos_minimum_version") ;;
    osx-arm64) cmake_flags+=(-D CMAKE_OSX_ARCHITECTURES=arm64 -D CMAKE_OSX_DEPLOYMENT_TARGET="$macos_minimum_version") ;;
    linux-x64 | linux-arm64) ;;
    *) echo "Unsupported runtime identifier: $rid" >&2; exit 1 ;;
esac
# The C++ runtime is part of the library, so it loads on computers without Visual C++'s, or with an older libstdc++
case "$rid" in
    win-*) cmake_flags+=(-D CMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded) ;;
    linux-*) cmake_flags+=(-D "CMAKE_SHARED_LINKER_FLAGS=-static-libstdc++ -static-libgcc") ;;
esac

jobs="${BUILD_JOBS:-$(getconf _NPROCESSORS_ONLN 2> /dev/null || echo "${NUMBER_OF_PROCESSORS:-4}")}"

build_dir="$root/ext/.build/meshoptimizer-$rid"
output_dir="$root/lib/$rid/meshoptimizer"
rm -rf "$build_dir" "$output_dir"
mkdir -p "$output_dir/licenses"

echo "Building meshoptimizer $(git -C "$source_dir" describe --tags 2> /dev/null || echo "(unknown version)") for $rid"
cmake -S "$source_dir" -B "$build_dir" "${cmake_flags[@]}"
cmake --build "$build_dir" --config Release --parallel "$jobs"

case "$rid" in
    win-*)
        file="$output_dir/meshoptimizer.dll"
        cp -f "$(find "$build_dir" -name meshoptimizer.dll -path '*Release*' | head -n 1)" "$file"
        if grep -qaiE 'VCRUNTIME140|MSVCP140' "$file"; then
            echo "$file needs the Visual C++ runtime, which may not be installed" >&2
            exit 1
        fi
        ;;
    osx-*)
        file="$output_dir/libmeshoptimizer.dylib"
        cp -f "$build_dir/libmeshoptimizer.dylib" "$file"
        # The first two lines are the file and the library's own name
        libraries="$(otool -L "$file" | tail -n +3)"
        echo "$libraries"
        if grep -vE '/usr/lib/(libc\+\+|libSystem)\.' <<< "$libraries"; then
            echo "$file needs a library that isn't part of macOS" >&2
            exit 1
        fi
        ;;
    linux-*)
        file="$output_dir/libmeshoptimizer.so"
        cp -f "$build_dir/libmeshoptimizer.so" "$file"
        dynamic="$(readelf -d "$file")"
        echo "$dynamic"
        if grep -E 'NEEDED.*(libstdc\+\+|libgcc_s)' <<< "$dynamic"; then
            echo "$file needs a library that may not be installed" >&2
            exit 1
        fi
        ;;
esac

cp -f "$source_dir/LICENSE.md" "$output_dir/licenses/meshoptimizer.txt"

echo "Built: $file"
