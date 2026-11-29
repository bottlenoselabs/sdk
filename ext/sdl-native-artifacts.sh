#!/usr/bin/env bash
# Puts the native SDL libraries that CI's SDL native workflow (.github/workflows/sdl-native.yml) uploaded into lib/<runtime identifier>/,
# where the SDL.Native package project reads them; the same place ext/build-sdl.sh builds them to.
#
# Usage: ext/sdl-native-artifacts.sh <folder>
#   <folder>   Where the `sdl-native-<runtime identifier>` artifacts were downloaded, one subfolder each
set -euo pipefail

download="${1:?Usage: ext/sdl-native-artifacts.sh <folder with the downloaded sdl-native-* artifacts>}"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

found=false
for folder in "$download"/sdl-native-*; do
    [[ -d "$folder" ]] || continue
    rid="${folder##*/sdl-native-}"
    mkdir -p "$root/lib/$rid"
    cp -v "$folder"/* "$root/lib/$rid/"
    found=true
done

if [[ "$found" != "true" ]]; then
    echo "sdl-native-artifacts.sh: no sdl-native-* folders in $download" >&2
    exit 1
fi
