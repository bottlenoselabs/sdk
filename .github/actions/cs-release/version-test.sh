#!/usr/bin/env bash
# Tests version.sh
set -euo pipefail
cd "$(dirname "$0")"

# check <expected version, or `error`> <pre-release> <version> <year.month> [tags...]
check() {
    local expected="$1" actual
    actual="$(printf '%s\n' "${@:5}" | ./version.sh "$2" "$3" "$4" 2> /dev/null)" || actual="error"
    [[ "$actual" == "$expected" ]] || { echo "version.sh '$2' '$3' '$4' with the tags '${*:5}': expected $expected, but got $actual" >&2; exit 1; }
}

# The next one of the month. Tags of other months, of the old versions with the date, and others don't count
check 26.12.0 false "" 26.12
check 26.12.0 false "" 26.12 v2026.12.1-rc.2 native-builds v26.11.4 v26.1.2
check 26.12.1 false "" 26.12 v26.12.0
check 26.12.11 false "" 26.12 v26.12.9 v26.12.10 v26.12.2
check 27.1.0 false "" 27.1 v26.12.3 v27.10.5 v27.11.0

# Pre-releases are for the next full release
check 26.12.0-rc.1 true "" 26.12
check 26.12.0-rc.11 true "" 26.12 v26.12.0-rc.9 v26.12.0-rc.10
check 26.12.1-rc.1 true "" 26.12 v26.12.0-rc.2 v26.12.0
check 26.12.0 false "" 26.12 v26.12.0-rc.1 v26.12.0-rc.2

# One that was asked for
check 26.12.0 false 26.12.0 27.1
check 1.0.0-beta.2 true 1.0.0-beta.2 26.12
check error false 26.12 26.12
check error false 26.03.0 26.12
check error false v26.12.0 26.12
check error true 26.12.0 26.12
check error false 26.12.0-rc.1 26.12

echo "version.sh works."
