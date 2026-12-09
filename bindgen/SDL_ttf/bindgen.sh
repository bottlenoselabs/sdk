#!/usr/bin/env bash
set -euo pipefail

directory="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd "$directory/../.." && pwd)"
cd "$directory"

# shellcheck source=src/bash/host-rid.sh
source "$root/src/bash/host-rid.sh"

case "$HOST_RID_OS" in
    win) targets=(x86_64-pc-windows-msvc aarch64-pc-windows-msvc) ;;
    osx) targets=(x86_64-apple-darwin aarch64-apple-darwin) ;;
    linux) targets=(x86_64-unknown-linux-gnu aarch64-unknown-linux-gnu) ;;
esac

header="$root/ext/SDL_ttf/include/SDL3_ttf/SDL_ttf.h"

require_file() {
    if [[ ! -s "$1" ]]; then
        echo "bindgen.sh: $2 did not produce $1" >&2
        exit 1
    fi
}

(cd "$root" && dotnet tool restore > /dev/null)

case "${1:-}" in
    extract)
        if [[ ! -f "$root/ext/SDL/include/SDL3/SDL.h" || ! -f "$header" ]]; then
            echo "SDL and SDL_ttf headers not found; run: git submodule update --init --depth 1 ext/SDL ext/SDL_ttf" >&2
            exit 1
        fi
        rm -rf ./ffi

        config=./config-extract.json
        if [[ "$HOST_RID_OS" == "osx" && ! -d /Applications/Xcode.app ]]; then
            config=./config-extract.local.json
            CLANG_INCLUDE="$(xcrun clang -print-resource-dir)/include" SDK_INCLUDE="$(xcrun --sdk macosx --show-sdk-path)/usr/include" \
                perl -0777 -pe 's/\{/{\n  "isEnabledAutomaticallyFindSystemHeaders": false,\n  "systemIncludeDirectories": ["$ENV{CLANG_INCLUDE}", "$ENV{SDK_INCLUDE}"],/' \
                ./config-extract.json > "$config"
        fi

        log="$(mktemp)"
        dotnet tool run c2ffi extract --config "$config" 2>&1 | tee "$log"
        if grep -q "Could not find system include directory" "$log"; then
            echo "bindgen.sh: c2ffi couldn't find a target's C library headers:" >&2
            grep -o "Could not find system include directory: [^ ]*" "$log" | sort -u >&2
            exit 1
        fi
        rm -f "$log"

        for target in "${targets[@]}"; do
            require_file "./ffi/$target.json" "c2ffi extract"

            sizes="$(grep -A2 '"name": "struct TTF_Text"' "./ffi/$target.json" | grep -oE '"size_of": [0-9]+' | grep -oE '[0-9]+' | sort -u)"
            if [[ "$sizes" != "24" ]]; then
                echo "bindgen.sh: TTF_Text is ${sizes:-missing} bytes in ffi/$target.json instead of 24; the extraction for $target is wrong" >&2
                exit 1
            fi
        done
        ;;
    merge)
        rm -rf ./ffi-x
        log="$(mktemp)"
        dotnet tool run c2ffi merge --inputDirectoryPath ./ffi --outputFilePath ./ffi-x/cross-platform.json 2>&1 | tee "$log"
        require_file ./ffi-x/cross-platform.json "c2ffi merge"

        if grep -q "is not equal to all other platform nodes" "$log"; then
            echo "bindgen.sh: these differ between platforms, so they would be missing from the bindings:" >&2
            grep -o "The node '[^']*'" "$log" | sort -u >&2
            exit 1
        fi
        rm -f "$log"
        ;;
    generate)
        require_file ./ffi-x/cross-platform.json "the merge step"
        generated="$root/src/cs/production/Bindings/SDL.Ttf/Interop/Generated"
        mkdir -p "$generated"
        rm -f "$generated"/*.g.cs
        dotnet tool run c2cs generate --config ./config-generate-cs.json
        require_file "$generated/Interop.g.cs" "c2cs generate"

        sed -i.bak -E 's/^using Interop\.Runtime;/using bottlenoselabs.Bindings.Runtime;\nusing static bottlenoselabs.SDL.Interop;/' "$generated/Interop.g.cs"
        rm -f "$generated"/*.g.cs.bak

        differences="$(LC_ALL=C diff \
            <(grep -oE 'SDLCALL TTF_\w+' "$header" | cut -d ' ' -f 2 | LC_ALL=C sort -u) \
            <(grep -oE 'EntryPoint = "\w+"' "$generated/Interop.g.cs" | cut -d '"' -f 2 | LC_ALL=C sort -u) || true)"
        if [[ -n "$differences" ]]; then
            echo "bindgen.sh: the functions in SDL_ttf.h (<) and the bindings (>) differ:" >&2
            echo "$differences" >&2
            exit 1
        fi
        ;;
    *)
        echo "Usage: bindgen/SDL_ttf/bindgen.sh extract|merge|generate" >&2
        exit 1
        ;;
esac
