#!/usr/bin/env bash
# CI's store of finished native builds (SDL, SDL_ttf, ImGui, SDL_shadercross, msdf-atlas-gen, bc7enc, meshoptimizer): assets of one
# GitHub release in this repository, `native-builds`, one .tar.gz per platform, named after the inputs it was built from. Unlike
# Actions caches, release assets don't expire after 7 days unused and every branch can read them, so a build is never repeated for
# the same inputs, and macOS runners, which are scarce, are only needed when an input changes. Only pushes to the default branch
# write to it (see native-library.yml and shadercross-native.yml), so code that wasn't reviewed never puts binaries there.
#
# Usage, with GH_TOKEN set (writing needs `contents: write`):
#   ext/native-store.sh asset-name <name> <platform> <key>   Prints the asset's name: <name>-<platform>-<hash of key>.tar.gz
#   ext/native-store.sh has <asset>                          Exit code 0 if the asset is stored
#   ext/native-store.sh download <asset> <folder>            Extracts the asset into <folder>
#   ext/native-store.sh upload <asset> <folder>              Stores <folder>'s contents as the asset, replacing it if it exists
set -euo pipefail

tag="native-builds"
repository="${GITHUB_REPOSITORY:?Set GITHUB_REPOSITORY, for example to bottlenoselabs/sdk}"

# The key has commits and hashes; a short hash of it keeps the asset's name readable
asset_name() {
    local name="${1:?}" platform="${2:?}" key="${3:?}"
    local hash
    hash="$(printf '%s' "$key" | shasum -a 256 | cut -c1-16)"
    echo "$name-$platform-$hash.tar.gz"
}

has() {
    local asset="${1:?}"
    gh release view "$tag" --repo "$repository" --json assets --jq '.assets[].name' 2> /dev/null | grep -qxF "$asset"
}

download() {
    local asset="${1:?}" folder="${2:?}"
    local work
    work="$(mktemp -d)"
    gh release download "$tag" --repo "$repository" --pattern "$asset" --dir "$work"
    mkdir -p "$folder"
    tar -xzf "$work/$asset" -C "$folder"
    rm -rf "$work"
    echo "Downloaded $asset into $folder"
}

upload() {
    local asset="${1:?}" folder="${2:?}"
    if ! gh release view "$tag" --repo "$repository" > /dev/null 2>&1; then
        gh release create "$tag" --repo "$repository" --prerelease --target "${GITHUB_SHA:?}" --title "Native builds for CI" \
            --notes "Finished native builds of SDL, SDL_ttf, ImGui, SDL_shadercross, msdf-atlas-gen, bc7enc and meshoptimizer that CI reuses instead of building them again, one .tar.gz per platform, named after the inputs they were built from. Not a release of this repository: see ext/native-store.sh."
    fi
    local work
    work="$(mktemp -d)"
    tar -czf "$work/$asset" -C "$folder" .
    gh release upload "$tag" "$work/$asset" --repo "$repository" --clobber
    rm -rf "$work"
    echo "Stored $folder as $asset"
}

command="${1:?Usage: ext/native-store.sh asset-name|has|download|upload ...}"
shift
case "$command" in
    asset-name) asset_name "$@" ;;
    has) has "$@" ;;
    download) download "$@" ;;
    upload) upload "$@" ;;
    *) echo "Unknown command: $command" >&2; exit 2 ;;
esac
