#!/usr/bin/env bash
# Puts the native libraries and tools that CI's workflows (.github/workflows/native-library.yml and shadercross-native.yml) uploaded
# into lib/<runtime identifier>/<name>/, where the package projects read them: the same place the ext/build-*.sh scripts build them to.
#
# Usage: ext/native-artifacts.sh <folder>
#   <folder>   Where the `<name>-native-<runtime identifier>` artifacts were downloaded, one subfolder each, such as
#              SDL-native-osx-arm64 or SDL_shadercross-native-linux-x64. It doesn't need to have all of them
set -euo pipefail

download="${1:?Usage: ext/native-artifacts.sh <folder with the downloaded <name>-native-<runtime identifier> artifacts>}"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

found=false
for folder in "$download"/*-native-*; do
    [[ -d "$folder" ]] || continue
    artifact="$(basename "$folder")"
    name="${artifact%-native-*}"
    rid="${artifact##*-native-}"
    output="$root/lib/$rid/$name"
    rm -rf "$output"
    mkdir -p "$output"
    cp -R "$folder"/. "$output/"
    # Artifact downloads lose the executable permission
    for tool in shadercross msdf-atlas-gen; do
        [[ ! -f "$output/$tool" ]] || chmod +x "$output/$tool"
    done
    echo "lib/$rid/$name: $(ls "$output" | tr '\n' ' ')"
    found=true
done

if [[ "$found" != "true" ]]; then
    echo "native-artifacts.sh: no <name>-native-<runtime identifier> folders in $download" >&2
    exit 1
fi
