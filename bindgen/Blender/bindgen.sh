#!/usr/bin/env bash
# Generates the C# classes for Blender's modifiers (src/cs/production/Assetyard/Assetyard.Models3D.Blender/Generated) from RNA, Blender's description of
# its own API.
#
# Usage: bindgen/Blender/bindgen.sh <step>
#   extract    Read the modifiers of this computer's Blender (blender in PATH, or ASSETYARD_BLENDER) into rna.json.
#   generate   Write the C# classes from rna.json. Doesn't need Blender.
#
# rna.json is committed: CI has no Blender, and its changes show what a Blender upgrade changed.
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
