#!/usr/bin/env bash
set -euo pipefail

directory="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd "$directory/../.." && pwd)"
cd "$directory"

case "${1:-}" in
    extract)
        "${ASSETYARD_BLENDER:-blender}" --background --factory-startup --python-exit-code 1 --python ./extract.py -- "$directory/rna.json"
        ;;
    generate)
        dotnet run ./generate.cs -- ./rna.json "$root/src/cs/production/Assetyard/Assetyard.Models3D.Blender/Generated"
        ;;
    *)
        echo "Usage: bindgen/Blender/bindgen.sh extract|generate" >&2
        exit 2
        ;;
esac
