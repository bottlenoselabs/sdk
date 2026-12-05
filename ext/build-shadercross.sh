#!/usr/bin/env bash
# Builds the SDL_shadercross command line tool from the ext/SDL_shadercross submodule into lib/<runtime identifier>/SDL_shadercross/,
# with the libraries it needs next to it, so the folder works wherever it's copied. Assetyard runs the tool to compile HLSL shaders to
# SPIR-V (Vulkan), MSL (Metal) and DXIL (Direct3D 12), and bottlenoselabs.SDL.ShaderCross.Native packs the libraries, for apps that
# compile shaders while they run.
#
# Usage: ext/build-shadercross.sh [runtime identifier]
#   The runtime identifier defaults to this computer's, for example osx-arm64. Each operating system can only build for itself;
#   Windows and macOS can also build for their other CPU architecture (win-x64 and win-arm64, osx-x64 and osx-arm64). An Intel Mac
#   build on an Apple Silicon Mac needs Rosetta, which runs the tools that DirectXShaderCompiler builds to build itself.
#
# DirectXShaderCompiler (DXC): Microsoft's prebuilt binaries on Windows. Elsewhere DXC is built from source, which takes a long
# time (more than 10 minutes on a fast computer): Microsoft publishes none for macOS or Linux Arm64, and its Linux x64 build needs
# glibc 2.38, newer than the Ubuntu 22.04 this repository builds Linux on so the tool runs on older distributions too.
#
# Needs: the submodules of ext/SDL and ext/SDL_shadercross (see the error message below), CMake, and a
# C/C++ compiler: Visual Studio (Windows), Xcode command line tools (macOS), or GCC (Linux). On Linux, also patchelf.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
sdl_source_dir="$root/ext/SDL"
source_dir="$root/ext/SDL_shadercross"

# The oldest macOS that .NET 11 supports; matches ext/build-sdl.sh
macos_minimum_version="15.0"

# shellcheck source=src/bash/host-rid.sh
source "$root/src/bash/host-rid.sh"
rid="${1:-$HOST_RID}"
if [[ "${rid%%-*}" != "$HOST_RID_OS" ]]; then
    echo "Can't build $rid on this computer ($HOST_RID); build it on its own operating system" >&2
    exit 1
fi

# Built from source or downloaded: see the comment at the top
case "$rid" in
    win-x64 | win-arm64) vendored=OFF ;;
    osx-x64 | osx-arm64 | linux-x64 | linux-arm64) vendored=ON ;;
    *) echo "Unsupported runtime identifier: $rid" >&2; exit 1 ;;
esac

if [[ ! -f "$sdl_source_dir/CMakeLists.txt" || ! -f "$source_dir/external/SPIRV-Cross/CMakeLists.txt" ]] ||
    [[ "$vendored" == "ON" && ! -f "$source_dir/external/DirectXShaderCompiler/CMakeLists.txt" ]]; then
    echo "Submodules not found. Run:" >&2
    echo "  git submodule update --init --depth 1 ext/SDL ext/SDL_shadercross" >&2
    if [[ "$vendored" == "ON" ]]; then
        echo "  git -C ext/SDL_shadercross submodule update --init --recursive --depth 1" >&2
    else
        echo "  git -C ext/SDL_shadercross submodule update --init --depth 1 external/SPIRV-Cross" >&2
    fi
    exit 1
fi
command -v cmake > /dev/null || { echo "CMake is not installed" >&2; exit 1; }

# One compile job per CPU core. `--parallel` without a number lets Make start as many as it can at once, which for a large project
# such as DirectXShaderCompiler means hundreds of compilers and runs the computer out of memory. Set BUILD_JOBS to use fewer
jobs="${BUILD_JOBS:-$(getconf _NPROCESSORS_ONLN 2> /dev/null || echo "${NUMBER_OF_PROCESSORS:-4}")}"

cmake_flags=(-D CMAKE_BUILD_TYPE=Release)
case "$rid" in
    win-x64) cmake_flags+=(-A x64) ;;
    win-arm64) cmake_flags+=(-A ARM64) ;;
    osx-x64) cmake_flags+=(-D CMAKE_OSX_ARCHITECTURES=x86_64 -D CMAKE_OSX_DEPLOYMENT_TARGET="$macos_minimum_version") ;;
    osx-arm64) cmake_flags+=(-D CMAKE_OSX_ARCHITECTURES=arm64 -D CMAKE_OSX_DEPLOYMENT_TARGET="$macos_minimum_version") ;;
esac

build_dir="$root/ext/.build/SDL_shadercross-$rid"
prefix="$build_dir/install"
output_dir="$root/lib/$rid/SDL_shadercross"
rm -rf "$build_dir" "$output_dir"
mkdir -p "$build_dir" "$output_dir"
start=$SECONDS

# 1. SDL, which the tool uses for files and logging. Linux: no video or audio libraries needed
echo "== Building SDL for $rid"
sdl_flags=(-D SDL_SHARED=ON -D SDL_STATIC=OFF -D SDL_TEST_LIBRARY=OFF -D SDL_TESTS=OFF -D SDL_EXAMPLES=OFF)
[[ "$rid" == linux-* ]] && sdl_flags+=(-D SDL_UNIX_CONSOLE_BUILD=ON)
cmake -S "$sdl_source_dir" -B "$build_dir/SDL" -D CMAKE_INSTALL_PREFIX="$prefix" "${cmake_flags[@]}" "${sdl_flags[@]}"
cmake --build "$build_dir/SDL" --config Release --parallel "$jobs"
cmake --install "$build_dir/SDL" --config Release

# 2. Prebuilt DXC and SPIRV-Cross. Built from source (vendored), both are part of the SDL_shadercross build instead
# Empty when DXC is built from source; expanded with ${...+...} below, since macOS's bash 3.2 treats an empty array as unset
shadercross_flags=()
if [[ "$vendored" == "OFF" ]]; then
    echo "== Downloading DirectXShaderCompiler"
    # Into ext/SDL_shadercross/external/DirectXShaderCompiler-binaries, which SDL_shadercross looks in, and git ignores
    cmake -D CMAKE_SYSTEM_NAME=Windows -P "$source_dir/build-scripts/download-prebuilt-DirectXShaderCompiler.cmake"

    echo "== Building SPIRV-Cross"
    cmake -S "$source_dir/external/SPIRV-Cross" -B "$build_dir/SPIRV-Cross" -D CMAKE_INSTALL_PREFIX="$prefix" "${cmake_flags[@]}" \
        -D SPIRV_CROSS_SHARED=ON -D SPIRV_CROSS_STATIC=ON -D SPIRV_CROSS_CLI=OFF -D SPIRV_CROSS_ENABLE_TESTS=OFF
    cmake --build "$build_dir/SPIRV-Cross" --config Release --parallel "$jobs"
    cmake --install "$build_dir/SPIRV-Cross" --config Release
    shadercross_flags+=(-D "spirv_cross_c_shared_ROOT=$prefix;$prefix/share/spirv_cross_c_shared")
fi

# 3. SDL_shadercross and its command line tool
echo "== Building SDL_shadercross (DXC from source: $vendored)"
cmake -S "$source_dir" -B "$build_dir/SDL_shadercross" -D CMAKE_INSTALL_PREFIX="$prefix" -D CMAKE_PREFIX_PATH="$prefix" \
    "${cmake_flags[@]}" ${shadercross_flags[@]+"${shadercross_flags[@]}"} \
    -D SDLSHADERCROSS_VENDORED="$vendored" \
    -D SDLSHADERCROSS_CLI=ON \
    -D SDLSHADERCROSS_SHARED=ON \
    -D SDLSHADERCROSS_STATIC=OFF \
    -D SDLSHADERCROSS_INSTALL=ON \
    -D SDLSHADERCROSS_INSTALL_CPACK=OFF \
    -D SDLSHADERCROSS_TESTS=OFF
cmake --build "$build_dir/SDL_shadercross" --config Release --parallel "$jobs"
cmake --install "$build_dir/SDL_shadercross" --config Release

# 4. The tool and the libraries it loads, in one folder
echo "== Collecting into lib/$rid/SDL_shadercross"
dxc_dir="$source_dir/external/DirectXShaderCompiler-binaries"
case "$rid" in
    win-*)
        arch="${rid#win-}"
        cp -f "$prefix/bin/shadercross.exe" "$prefix"/bin/*.dll "$output_dir/"
        cp -f "$dxc_dir/windows/bin/$arch/dxcompiler.dll" "$dxc_dir/windows/bin/$arch/dxil.dll" "$output_dir/"
        ;;
    osx-*)
        cp -f "$prefix/bin/shadercross" "$output_dir/"
        # Every library the tool loads through @rpath, and the ones those load, under the name they're loaded by
        queue=("$output_dir/shadercross")
        while ((${#queue[@]} > 0)); do
            file="${queue[0]}"
            queue=("${queue[@]:1}")
            while read -r name; do
                [[ -e "$output_dir/$name" ]] && continue
                cp -fL "$prefix/lib/$name" "$output_dir/$name"
                queue+=("$output_dir/$name")
            done < <(otool -L "$file" | awk '/@rpath\// { sub(".*@rpath/", "", $1); print $1 }')
        done
        # DXC loads dxil itself, by name, to sign DXIL shaders
        [[ -e "$output_dir/libdxil.dylib" ]] || cp -fL "$prefix/lib/libdxil.dylib" "$output_dir/"
        # The names .NET looks for ([LibraryImport("SDL3_shadercross")]), and the one bottlenoselabs.SDL.Native gives SDL, so the
        # bottlenoselabs.SDL.ShaderCross.Native package loads the app's own SDL instead of a second copy
        mv "$output_dir/libSDL3.0.dylib" "$output_dir/libSDL3.dylib"
        mv "$output_dir/libSDL3_shadercross.0.dylib" "$output_dir/libSDL3_shadercross.dylib"
        install_name_tool -id "@rpath/libSDL3.dylib" "$output_dir/libSDL3.dylib"
        install_name_tool -id "@rpath/libSDL3_shadercross.dylib" "$output_dir/libSDL3_shadercross.dylib"
        for file in "$output_dir"/shadercross "$output_dir"/libSDL3_shadercross.dylib; do
            install_name_tool -change "@rpath/libSDL3.0.dylib" "@rpath/libSDL3.dylib" \
                -change "@rpath/libSDL3_shadercross.0.dylib" "@rpath/libSDL3_shadercross.dylib" "$file"
        done
        # Look for libraries next to whichever file loads them, and nowhere on the build computer
        for file in "$output_dir"/*; do
            while read -r rpath; do
                install_name_tool -delete_rpath "$rpath" "$file"
            done < <(otool -l "$file" | awk '/cmd LC_RPATH/ { getline; getline; print $2 }' | sort -u)
            install_name_tool -add_rpath "@loader_path" "$file"
            # Changing load commands breaks the signature; re-sign, or macOS refuses to load the file
            codesign --force --sign - "$file"
        done
        ;;
    linux-*)
        cp -f "$prefix/bin/shadercross" "$output_dir/"
        queue=("$output_dir/shadercross")
        while ((${#queue[@]} > 0)); do
            file="${queue[0]}"
            queue=("${queue[@]:1}")
            while read -r name; do
                [[ -e "$output_dir/$name" ]] && continue
                if [[ -e "$prefix/lib/$name" ]]; then
                    cp -fL "$prefix/lib/$name" "$output_dir/$name"
                    queue+=("$output_dir/$name")
                fi
            done < <(readelf -d "$file" | awk '/\(NEEDED\)/ { gsub(/[\[\]]/, "", $5); print $5 }')
        done
        [[ -e "$output_dir/libdxil.so" ]] || cp -fL "$prefix/lib/libdxil.so" "$output_dir/"
        # The names .NET looks for ([LibraryImport("SDL3_shadercross")]), and the one bottlenoselabs.SDL.Native gives SDL, so the
        # bottlenoselabs.SDL.ShaderCross.Native package loads the app's own SDL instead of a second copy
        mv "$output_dir/libSDL3.so.0" "$output_dir/libSDL3.so"
        mv "$output_dir/libSDL3_shadercross.so.0" "$output_dir/libSDL3_shadercross.so"
        patchelf --set-soname libSDL3.so "$output_dir/libSDL3.so"
        patchelf --set-soname libSDL3_shadercross.so "$output_dir/libSDL3_shadercross.so"
        for file in "$output_dir"/shadercross "$output_dir"/libSDL3_shadercross.so; do
            patchelf --replace-needed libSDL3.so.0 libSDL3.so --replace-needed libSDL3_shadercross.so.0 libSDL3_shadercross.so "$file"
        done
        for file in "$output_dir"/*; do
            # shellcheck disable=SC2016 # $ORIGIN is for the dynamic loader, not the shell
            patchelf --set-rpath '$ORIGIN' "$file"
        done
        ;;
esac

# Licenses of everything in the folder
mkdir -p "$output_dir/licenses"
cp -f "$source_dir/LICENSE.txt" "$output_dir/licenses/SDL_shadercross.txt"
cp -f "$sdl_source_dir/LICENSE.txt" "$output_dir/licenses/SDL.txt"
cp -f "$source_dir/external/SPIRV-Cross/LICENSE" "$output_dir/licenses/SPIRV-Cross.txt"
if [[ "$vendored" == "ON" ]]; then
    cp -f "$source_dir/external/DirectXShaderCompiler/LICENSE.TXT" "$output_dir/licenses/DirectXShaderCompiler.txt"
    # Compiled into DXC
    cp -f "$source_dir/external/SPIRV-Tools/LICENSE" "$output_dir/licenses/SPIRV-Tools.txt"
    cp -f "$source_dir/external/SPIRV-Headers/LICENSE" "$output_dir/licenses/SPIRV-Headers.txt"
    cp -f "$source_dir/external/DirectXShaderCompiler/external/DirectX-Headers/LICENSE" "$output_dir/licenses/DirectX-Headers.txt"
else
    # Microsoft's download has more licenses. Its ReleaseNotes.md says that this is the one for all files except d3d12shader.h, which
    # isn't in the folder
    cp -f "$dxc_dir/windows/LICENSE-LLVM.txt" "$output_dir/licenses/DirectXShaderCompiler.txt"
fi

echo "Built in $((SECONDS - start)) seconds: $(ls "$output_dir" | tr '\n' ' ')"
