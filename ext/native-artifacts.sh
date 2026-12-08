#!/usr/bin/env bash
# Puts the native libraries and tools that CI's workflows (.github/workflows/native-library.yml and shadercross-native.yml) uploaded
# into lib/<runtime identifier>/<name>/, where the package projects read them: the same place the ext/build-*.sh scripts build them to.
#
# Usage: ext/native-artifacts.sh <folder>
#   <folder>   Where the artifacts were downloaded, one subfolder each. It doesn't need to have all of them. Two kinds:
#              - `<name>-native-<runtime identifier>`, one platform that was built, such as SDL-native-osx-arm64;
#              - `<name>-native-stored`, the platforms that came from the store, one `<runtime identifier>/` folder each.
set -euo pipefail

download="${1:?Usage: ext/native-artifacts.sh <folder with the downloaded <name>-native-<runtime identifier> artifacts>}"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

# Copies one platform's build into lib/<runtime identifier>/<name>/
place() {
    local name="$1" rid="$2" folder="$3"
    local output="$root/lib/$rid/$name"
    rm -rf "$output"
    mkdir -p "$output"
    cp -R "$folder"/. "$output/"
    # Artifact downloads lose the executable permission
    local tool
    for tool in shadercross msdf-atlas-gen bc7enc; do
        [[ ! -f "$output/$tool" ]] || chmod +x "$output/$tool"
    done
    echo "lib/$rid/$name: $(ls "$output" | tr '\n' ' ')"
}

found=false
for folder in "$download"/*-native-*; do
    [[ -d "$folder" ]] || continue
    artifact="$(basename "$folder")"
    name="${artifact%-native-*}"
    rid="${artifact##*-native-}"
    if [[ "$rid" == "stored" ]]; then
        for platform in "$folder"/*/; do
            [[ -d "$platform" ]] || continue
            place "$name" "$(basename "$platform")" "$platform"
            found=true
        done
    else
        place "$name" "$rid" "$folder"
        found=true
    fi
done

if [[ "$found" != "true" ]]; then
    echo "native-artifacts.sh: no <name>-native-<runtime identifier> or <name>-native-stored folders in $download" >&2
    exit 1
fi
