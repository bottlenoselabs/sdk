#!/usr/bin/env bash
# Generates the C# bindings for Dear ImGui (src/cs/production/GameEngine/ImGui/Interop/Generated) from its C API (ext/dcimgui/dcimgui.h), with the
# c2ffi and c2cs tools pinned in dotnet-tools.json.
#
# Usage: bindgen/ImGui/bindgen.sh <step>
#   extract    Read the C API for this operating system's targets (config-extract.json) into ffi/<target>.json.
#              Each operating system can only extract its own targets, so CI runs this on Windows, macOS and Linux.
#   merge      Combine every ffi/<target>.json into ffi-x/cross-platform.json.
#   generate   Write the C# bindings from ffi-x/cross-platform.json (config-generate-cs.json).
#
# Each step checks its output instead of trusting the exit code; see bindgen/SDL/bindgen.sh.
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

# Writes header/dcimgui.h: the C API with the same memory layout, but written so that c2ffi and c2cs make better C# of it
write_header() {
    rm -rf ./header
    mkdir ./header
    # 1. Structs are `struct ImFont_t` with a typedef ImFont, which becomes two C# structs, one inside the other. Use one name
    # 2. Some enums have no name. Name them as the others are: ImGuiDir_, for the typedef ImGuiDir
    # 3. c2cs puts every field of a bitfield at the same offset. Replace each bitfield with the one integer it's stored in
    perl -0777 -pe '
        s/\r//g;
        s/\b(Im\w+)_t\b/$1/g;
        s/^enum +\/\/ Forward declared enum type (\w+)\n(\{.*?^\});/typedef enum\n$2 $1_;/gms;
        s/(?:^ +unsigned int +\w+ *: *\d+;[^\n]*\n)+/    unsigned int PackedBits;\n/gm;
    ' "$root/ext/dcimgui/dcimgui.h" > ./header/dcimgui.h
    require_file ./header/dcimgui.h "perl"
}

(cd "$root" && dotnet tool restore > /dev/null)

case "${1:-}" in
    extract)
        [[ -f "$root/ext/imgui/imconfig.h" ]] || { echo "ImGui headers not found; run: git submodule update --init --depth 1 ext/imgui" >&2; exit 1; }
        rm -rf ./ffi
        write_header

        # c2ffi only looks for clang's own headers inside Xcode. On a Mac with just the Xcode command line tools, tell it where they are
        config=./config-extract.json
        if [[ "$HOST_RID_OS" == "osx" && ! -d /Applications/Xcode.app ]]; then
            config=./config-extract.local.json  # Beside the original, because paths in it are relative to it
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

            # A vertex is two ImVec2 and a 32-bit color; any other size means the headers were read wrong
            sizes="$(grep -A2 '"name": "struct ImDrawVert"' "./ffi/$target.json" | grep -oE '"size_of": [0-9]+' | grep -oE '[0-9]+' | sort -u)"
            if [[ "$sizes" != "20" ]]; then
                echo "bindgen.sh: ImDrawVert is ${sizes:-missing} bytes in ffi/$target.json instead of 20; the extraction for $target is wrong" >&2
                exit 1
            fi
        done
        ;;
    merge)
        rm -rf ./ffi-x
        log="$(mktemp)"
        dotnet tool run c2ffi merge --inputDirectoryPath ./ffi --outputFilePath ./ffi-x/cross-platform.json 2>&1 | tee "$log"
        require_file ./ffi-x/cross-platform.json "c2ffi merge"

        # c2ffi leaves out what isn't the same on every platform. ImGui has nothing like that, except what config-extract.json blocks
        if grep -q "is not equal to all other platform nodes" "$log"; then
            echo "bindgen.sh: these differ between platforms, so they would be missing from the bindings:" >&2
            grep -o "The node '[^']*'" "$log" | sort -u >&2
            exit 1
        fi
        rm -f "$log"
        ;;
    generate)
        require_file ./ffi-x/cross-platform.json "the merge step"
        generated="$root/src/cs/production/GameEngine/ImGui/Interop/Generated"
        rm -f "$generated"/*.g.cs
        dotnet tool run c2cs generate --config ./config-generate-cs.json
        require_file "$generated/Interop.g.cs" "c2cs generate"

        # Move c2cs's runtime helpers (CBool, CString, ...) into this library's namespace; see bindgen/SDL/bindgen.sh
        sed -i.bak -E 's/^(namespace|using) Interop\.Runtime;/\1 bottlenoselabs.ImGui.Runtime;/' "$generated"/*.g.cs
        rm -f "$generated"/*.g.cs.bak
        if grep -q "Interop\.Runtime" "$generated"/*.g.cs; then
            echo "bindgen.sh: the generated code still refers to Interop.Runtime" >&2
            exit 1
        fi

        # c2cs removes "const" from the middle of names. Put it back, then check that every function is in the C API
        sed -i.bak -e 's/ImGui_SetNextWindowSizeraints/ImGui_SetNextWindowSizeConstraints/g' -e 's/ImVector_ruct/ImVector_Construct/g' "$generated/Interop.g.cs"
        rm -f "$generated/Interop.g.cs.bak"
        unknown="$(LC_ALL=C comm -23 \
            <(grep -oE 'EntryPoint = "\w+"' "$generated/Interop.g.cs" | cut -d '"' -f 2 | LC_ALL=C sort -u) \
            <(grep -oE '\w+' "$root/ext/dcimgui/dcimgui.h" | LC_ALL=C sort -u))"
        if [[ -n "$unknown" ]]; then
            echo "bindgen.sh: these functions aren't in ext/dcimgui/dcimgui.h, so c2cs changed their names: $unknown" >&2
            exit 1
        fi

        # ImGui's functions take `ImGuiWindowFlags`, an int, and its values are in the enum `ImGuiWindowFlags_`. mappedNames makes them
        # one C# enum, and a new version of ImGui can add enums
        if grep -E "public enum \w+_ " "$generated/Interop.g.cs" >&2; then
            echo "bindgen.sh: add the enums above to mappedNames in config-generate-cs.json, without the _ at the end" >&2
            exit 1
        fi
        ;;
    *)
        echo "Usage: bindgen/ImGui/bindgen.sh extract|merge|generate" >&2
        exit 1
        ;;
esac
