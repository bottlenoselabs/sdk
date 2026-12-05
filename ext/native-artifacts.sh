#!/usr/bin/env bash
# Puts the native SDL, SDL_ttf and ImGui libraries that CI's Native library workflow (.github/workflows/native-library.yml) uploaded into
# lib/<runtime identifier>/, where the SDL.Native, SDL.Ttf and GameEngine package projects read them; the same place ext/build-sdl.sh,
# ext/build-ttf.sh and ext/build-imgui.sh build them to.
#
# Usage: ext/native-artifacts.sh <folder>
#   <folder>   Where the `<name>-native-<runtime identifier>` artifacts were downloaded, one subfolder each, with the names sdl, ttf
#              and imgui. It doesn't need to have all of them
set -euo pipefail

download="${1:?Usage: ext/native-artifacts.sh <folder with the downloaded sdl-native-*, ttf-native-* and imgui-native-* artifacts>}"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

found=false
for folder in "$download"/sdl-native-* "$download"/ttf-native-* "$download"/imgui-native-*; do
    [[ -d "$folder" ]] || continue
    rid="${folder##*-native-}"
    mkdir -p "$root/lib/$rid"
    cp -Rv "$folder"/* "$root/lib/$rid/"
    found=true
done

if [[ "$found" != "true" ]]; then
    echo "native-artifacts.sh: no sdl-native-*, ttf-native-* or imgui-native-* folders in $download" >&2
    exit 1
fi
