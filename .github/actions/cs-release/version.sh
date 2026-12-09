#!/usr/bin/env bash
set -euo pipefail

is_prerelease="$1"
version="$2"
month="$3"
tags="$(cat)"

fail() {
    echo "::error::$1" >&2
    exit 1
}

if [[ -n "$version" ]]; then
    number='(0|[1-9][0-9]*)'
    [[ "$version" =~ ^$number\.$number\.$number(-[0-9A-Za-z.-]+)?$ ]] ||
        fail "'$version' isn't a version with three numbers, such as 26.12.0 or 26.12.0-rc.1"
    if [[ "$is_prerelease" == "true" ]]; then
        [[ "$version" == *-* ]] || fail "$version is a full release: turn off pre-release, or add a suffix, such as $version-rc.1"
    else
        [[ "$version" != *-* ]] || fail "$version is a pre-release: turn on pre-release, or leave out the suffix"
    fi
    echo "$version"
    exit 0
fi

highest() {
    local prefix="$1"
    local tag
    while IFS= read -r tag; do
        tag="${tag%$'\r'}"
        [[ "$tag" == "$prefix"* && "${tag#"$prefix"}" =~ ^[0-9]+$ ]] && echo "${tag#"$prefix"}"
    done <<< "$tags" | sort -n | tail -n 1
}

last="$(highest "v$month." || true)"
version="$month.$((${last:--1} + 1))"
if [[ "$is_prerelease" == "true" ]]; then
    last="$(highest "v$version-rc." || true)"
    version="$version-rc.$((${last:-0} + 1))"
fi
echo "$version"
