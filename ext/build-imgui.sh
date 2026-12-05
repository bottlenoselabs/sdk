#!/usr/bin/env bash
# Builds Dear ImGui from the ext/imgui submodule, with its C API from ext/dcimgui, into lib/<runtime identifier>/imgui/, with the file name
# .NET loads:
#   Windows: dcimgui.dll   macOS: libdcimgui.dylib   Linux: libdcimgui.so
#
# Usage: ext/build-imgui.sh [runtime identifier]
#   The runtime identifier defaults to this computer's, for example osx-arm64. Each operating system can only build for itself;
#   Windows and macOS can also build for their other CPU architecture (win-x64 and win-arm64, osx-x64 and osx-arm64).
#
# Needs: CMake, and a C++ compiler: Visual Studio (Windows), Xcode command line tools (macOS), or GCC (Linux).
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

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

if [[ ! -f "$root/ext/imgui/imgui.h" ]]; then
    echo "ImGui source not found in ext/imgui; run: git submodule update --init --depth 1 ext/imgui" >&2
    exit 1
fi
command -v cmake > /dev/null || { echo "CMake is not installed" >&2; exit 1; }

case "$rid" in
    win-x64) platform_flags=(-A x64) ;;
    win-arm64) platform_flags=(-A ARM64) ;;
    osx-x64) platform_flags=(-D CMAKE_OSX_ARCHITECTURES=x86_64 -D CMAKE_OSX_DEPLOYMENT_TARGET="$macos_minimum_version") ;;
    osx-arm64) platform_flags=(-D CMAKE_OSX_ARCHITECTURES=arm64 -D CMAKE_OSX_DEPLOYMENT_TARGET="$macos_minimum_version") ;;
    linux-x64 | linux-arm64) platform_flags=() ;;
    *) echo "Unsupported runtime identifier: $rid" >&2; exit 1 ;;
esac

jobs="${BUILD_JOBS:-$(getconf _NPROCESSORS_ONLN 2> /dev/null || echo "${NUMBER_OF_PROCESSORS:-4}")}"

build_dir="$root/ext/.build/imgui-$rid"
output_dir="$root/lib/$rid/imgui"
rm -rf "$build_dir" "$output_dir"
mkdir -p "$output_dir"

cmake -S "$root/ext/dcimgui" -B "$build_dir" -D CMAKE_BUILD_TYPE=Release ${platform_flags[@]+"${platform_flags[@]}"}
cmake --build "$build_dir" --config Release --parallel "$jobs"

case "$rid" in
    win-*) file="Release/dcimgui.dll" ;;
    osx-*) file="libdcimgui.dylib" ;;
    linux-*) file="libdcimgui.so" ;;
esac
cp -f "$build_dir/$file" "$output_dir/"

echo "Built: $output_dir/$(basename "$file")"
