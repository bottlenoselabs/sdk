#!/usr/bin/env bash
# Puts the SDL_shadercross builds that CI's workflow (.github/workflows/shadercross-native.yml) uploaded into
# lib/shadercross/<platform>/, the same place ext/build-shadercross.sh builds them to.
#
# Usage: ext/shadercross-native-artifacts.sh <folder>
#   <folder>   Where the `shadercross-native-<platform>` artifacts were downloaded, one subfolder each
set -euo pipefail

download="${1:?Usage: ext/shadercross-native-artifacts.sh <folder with the downloaded shadercross-native-* artifacts>}"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

found=false
for folder in "$download"/shadercross-native-*; do
    [[ -d "$folder" ]] || continue
    platform="${folder##*/shadercross-native-}"
    mkdir -p "$root/lib/shadercross/$platform"
    cp -R "$folder"/. "$root/lib/shadercross/$platform/"
    # Artifact downloads lose the executable permission
    [[ -f "$root/lib/shadercross/$platform/shadercross" ]] && chmod +x "$root/lib/shadercross/$platform/shadercross"
    echo "lib/shadercross/$platform: $(ls "$root/lib/shadercross/$platform" | tr '\n' ' ')"
    found=true
done

if [[ "$found" != "true" ]]; then
    echo "shadercross-native-artifacts.sh: no shadercross-native-* folders in $download" >&2
    exit 1
fi
