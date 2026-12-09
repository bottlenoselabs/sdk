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

        if grep -q "Could not find system include directory" "$log"; then
            echo "bindgen.sh: c2ffi couldn't find a target's C library headers:" >&2
            grep -o "Could not find system include directory: [^ ]*" "$log" | sort -u >&2
            exit 1
        fi
        rm -f "$log"

        for target in "${targets[@]}"; do
            require_file "./ffi/$target.json" "c2ffi extract"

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

        perl -pe 's/(?<=[A-Za-z0-9])Const(?=[A-Za-z])/C0nst/g' ./ffi-x/cross-platform.json > ./ffi-x/cross-platform.c2cs.json
        dotnet tool run c2cs generate --config ./config-generate-cs.json
        require_file "$generated/Interop.g.cs" "c2cs generate"
        require_file "$generated/Runtime.g.cs" "c2cs generate"
        sed -i.bak -e 's/C0nst/Const/g' "$generated"/*.g.cs
        rm -f "$generated"/*.g.cs.bak ./ffi-x/cross-platform.c2cs.json

        api="$(sed -n '/^  "functions": {$/,/^  },*$/p' ./ffi-x/cross-platform.json | grep -oE '^    "\w+": \{$' | cut -d '"' -f 2 | LC_ALL=C sort -u || true)"
        bound="$(grep -oE 'EntryPoint = "\w+"' "$generated/Interop.g.cs" | cut -d '"' -f 2 | LC_ALL=C sort -u || true)"
        if [[ -z "$api" || "$api" != "$bound" ]]; then
            echo "bindgen.sh: the bindings don't have the functions of ffi-x/cross-platform.json (<), or have others (>):" >&2
            diff <(echo "$api") <(echo "$bound") >&2 || true
            exit 1
        fi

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
