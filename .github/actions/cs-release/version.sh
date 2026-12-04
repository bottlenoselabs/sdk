#!/usr/bin/env bash
# Prints the version to release: the one that was asked for, or the next one of this month. Versions are <year>.<month>.<number>: the first
# release of December 2026 is 26.12.0, and the next one that month 26.12.1. Pre-releases come before it: 26.12.0-rc.1, 26.12.0-rc.2.
#
# Usage: version.sh <is it a pre-release: true or false> <version, or empty> <year.month> < <the repository's Git tags, one on each line>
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
    # Three numbers without leading zeros, as NuGet writes versions: the Git tag has to be the same as the packages' version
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

# The highest number that follows a prefix in the tags, or nothing. Only tags that end there: not those of pre-releases for a full one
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
