#!/usr/bin/env bash
# Checks a SDL_shadercross build from ext/build-shadercross.sh: runs the tool from lib/shadercross/<platform>/, with no library
# paths set, to compile a vertex and a fragment shader to SPIR-V, MSL, DXIL and JSON. Fails if any output is missing or empty, or
# if a broken shader doesn't fail.
#
# Usage: ext/test-shadercross.sh [platform]   (as for ext/build-shadercross.sh; defaults to this computer's)
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
# shellcheck source=src/bash/host-rid.sh
source "$root/src/bash/host-rid.sh"
default_platform="$HOST_RID"
[[ "$HOST_RID_OS" == "osx" ]] && default_platform="osx"
platform="${1:-$default_platform}"

tool="$root/lib/shadercross/$platform/shadercross"
[[ "$platform" == win-* ]] && tool="$tool.exe"
[[ -f "$tool" ]] || { echo "No tool at $tool; build it with: ext/build-shadercross.sh $platform" >&2; exit 1; }
# Artifact downloads lose the executable permission
chmod +x "$tool"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

cat > "$work/Test.vert.hlsl" << 'EOF'
cbuffer Transform : register(b0, space1)
{
    float4x4 ViewProjection;
};

struct Output
{
    float2 TexCoord : TEXCOORD0;
    float4 Position : SV_Position;
};

Output main(float3 position : TEXCOORD0, float2 texCoord : TEXCOORD1)
{
    Output output;
    output.TexCoord = texCoord;
    output.Position = mul(ViewProjection, float4(position, 1.0f));
    return output;
}
EOF

cat > "$work/Test.frag.hlsl" << 'EOF'
Texture2D<float4> Texture : register(t0, space2);
SamplerState Sampler : register(s0, space2);

float4 main(float2 texCoord : TEXCOORD0) : SV_Target0
{
    return Texture.Sample(Sampler, texCoord);
}
EOF

for shader in Test.vert Test.frag; do
    for format in spv msl dxil json; do
        output="$work/$shader.$format"
        "$tool" "$work/$shader.hlsl" --output "$output"
        [[ -s "$output" ]] || { echo "$shader.$format is missing or empty" >&2; exit 1; }
        echo "$shader.$format: $(wc -c < "$output") bytes"
    done
done

# The fragment shader samples one texture, so SDL needs one sampler for it
grep -q '"samplers": 1' "$work/Test.frag.json" || { echo "Test.frag.json: expected one sampler: $(cat "$work/Test.frag.json")" >&2; exit 1; }

printf 'float4 main() : SV_Target0 { return undefinedThing; }\n' > "$work/Broken.frag.hlsl"
if "$tool" "$work/Broken.frag.hlsl" --output "$work/Broken.frag.spv" 2> "$work/broken.log"; then
    echo "A broken shader compiled without an error" >&2
    exit 1
fi
grep -q "undeclared identifier 'undefinedThing'" "$work/broken.log" || { echo "Unexpected error output: $(cat "$work/broken.log")" >&2; exit 1; }

echo "SDL_shadercross for $platform works"
