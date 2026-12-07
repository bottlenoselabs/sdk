#!/usr/bin/env bash
# Generates the C# bindings for SDL (src/cs/production/Bindings/SDL/Interop/Generated) from the headers in the ext/SDL submodule, with the
# c2ffi and c2cs tools pinned in dotnet-tools.json, and the types that every library of bindings shares (src/cs/production/Bindings/Runtime).
#
# Usage: bindgen/SDL/bindgen.sh <step>
#   extract    Read SDL's C API for this operating system's targets (config-extract.json) into ffi/<target>.json.
#              Each operating system can only extract its own targets, so CI runs this on Windows, macOS and Linux.
#   merge      Combine every ffi/<target>.json into ffi-x/cross-platform.json.
#   generate   Write the C# bindings from ffi-x/cross-platform.json (config-generate-cs.json), and check that they have every function.
#
# c2ffi can exit with 0 even when extraction fails, and only warns when it can't find a target's C library headers (then
# extracts wrong type sizes), so each step checks its output instead of trusting the exit code. See
# https://github.com/bottlenoselabs/c2ffi/issues/49.
set -euo pipefail

directory="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd "$directory/../.." && pwd)"
cd "$directory"

# HOST_RID_OS: this computer's operating system part of the .NET runtime identifier (win, osx, linux)
# shellcheck source=src/bash/host-rid.sh
source "$root/src/bash/host-rid.sh"

case "$HOST_RID_OS" in
    win) targets=(x86_64-pc-windows-msvc aarch64-pc-windows-msvc) ;;
    osx) targets=(x86_64-apple-darwin aarch64-apple-darwin) ;;
    linux) targets=(x86_64-unknown-linux-gnu aarch64-unknown-linux-gnu) ;;
esac

require_file() {
    if [[ ! -s "$1" ]]; then
        echo "bindgen.sh: $2 did not produce $1" >&2
        exit 1
    fi
}

(cd "$root" && dotnet tool restore > /dev/null)

case "${1:-}" in
    extract)
        [[ -f "$root/ext/SDL/include/SDL3/SDL.h" ]] || { echo "SDL headers not found; run: git submodule update --init --depth 1 ext/SDL" >&2; exit 1; }
        rm -rf ./ffi
        log="$(mktemp)"
        dotnet tool run c2ffi extract --config ./config-extract.json 2>&1 | tee "$log"

        # Without a target's C library headers, clang treats unknown types such as int64_t as int, so every size is wrong
        if grep -q "Could not find system include directory" "$log"; then
            echo "bindgen.sh: c2ffi couldn't find a target's C library headers:" >&2
            grep -o "Could not find system include directory: [^ ]*" "$log" | sort -u >&2
            exit 1
        fi
        rm -f "$log"

        for target in "${targets[@]}"; do
            require_file "./ffi/$target.json" "c2ffi extract"

            # SDL guarantees SDL_Event is 128 bytes on every platform (SDL_COMPILE_TIME_ASSERT in SDL_events.h); any other size
            # means the headers were read wrong
            sizes="$(grep -A2 '"name": "union SDL_Event"' "./ffi/$target.json" | grep -oE '"size_of": [0-9]+' | grep -oE '[0-9]+' | sort -u)"
            if [[ "$sizes" != "128" ]]; then
                echo "bindgen.sh: SDL_Event is ${sizes:-missing} bytes in ffi/$target.json instead of 128; the extraction for $target is wrong" >&2
                exit 1
            fi
        done
        ;;
    merge)
        rm -rf ./ffi-x
        dotnet tool run c2ffi merge --inputDirectoryPath ./ffi --outputFilePath ./ffi-x/cross-platform.json
        require_file ./ffi-x/cross-platform.json "c2ffi merge"
        ;;
    generate)
        require_file ./ffi-x/cross-platform.json "the merge step"
        generated="$root/src/cs/production/Bindings/SDL/Interop/Generated"
        runtime="$root/src/cs/production/Bindings/Runtime/Generated"
        rm -f "$generated"/*.g.cs "$runtime"/*.g.cs

        # c2cs removes "Const" from the middle of the names of functions and types. SDL_SetGPUBlendConstants becomes SDL_SetGPUBlendants,
        # which SDL doesn't have, and SDL_IOFromConstMem becomes SDL_IOFromMem, which is another function, so one of the two is lost.
        # So c2cs reads a copy of the API with "C0nst" in those names, and "Const" is put back in what it writes
        perl -pe 's/(?<=[A-Za-z0-9])Const(?=[A-Za-z])/C0nst/g' ./ffi-x/cross-platform.json > ./ffi-x/cross-platform.c2cs.json
        dotnet tool run c2cs generate --config ./config-generate-cs.json
        require_file "$generated/Interop.g.cs" "c2cs generate"
        require_file "$generated/Runtime.g.cs" "c2cs generate"
        sed -i.bak -e 's/C0nst/Const/g' "$generated"/*.g.cs
        rm -f "$generated"/*.g.cs.bak ./ffi-x/cross-platform.c2cs.json

        # Every function of the C API has to be in the bindings by its own name, and nothing else
        api="$(sed -n '/^  "functions": {$/,/^  },*$/p' ./ffi-x/cross-platform.json | grep -oE '^    "\w+": \{$' | cut -d '"' -f 2 | LC_ALL=C sort -u || true)"
        bound="$(grep -oE 'EntryPoint = "\w+"' "$generated/Interop.g.cs" | cut -d '"' -f 2 | LC_ALL=C sort -u || true)"
        if [[ -z "$api" || "$api" != "$bound" ]]; then
            echo "bindgen.sh: the bindings don't have the functions of ffi-x/cross-platform.json (<), or have others (>):" >&2
            diff <(echo "$api") <(echo "$bound") >&2 || true
            exit 1
        fi

        # c2cs puts its runtime helpers (CBool, CString, ...) next to each library's bindings, in the namespace Interop.Runtime. SDL's,
        # SDL_ttf's and ImGui's bindings share one copy, in bottlenoselabs.Bindings.Runtime, which SDL's assembly has: SDL_ttf's and
        # ImGui's are generated without it. bottlenoselabs.SDL.Interop is the class with the bindings, so Interop.Runtime can't be a
        # namespace. See https://github.com/bottlenoselabs/c2cs/issues/200
        mkdir -p "$runtime"
        mv "$generated/Runtime.g.cs" "$runtime/Runtime.g.cs"
        sed -i.bak -E 's/^(namespace|using) Interop\.Runtime;/\1 bottlenoselabs.Bindings.Runtime;/' "$generated"/*.g.cs "$runtime"/*.g.cs
        rm -f "$generated"/*.g.cs.bak "$runtime"/*.g.cs.bak
        if grep -q "Interop\.Runtime" "$generated"/*.g.cs "$runtime"/*.g.cs; then
            echo "bindgen.sh: the generated code still refers to Interop.Runtime" >&2
            exit 1
        fi
        ;;
    *)
        echo "Usage: bindgen/SDL/bindgen.sh extract|merge|generate" >&2
        exit 1
        ;;
esac
