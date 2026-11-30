// Blobs of lava drifting around: each adds heat that falls off with distance, and the total heat picks a color from Palette
#include "Palette.hlsli"

cbuffer Uniforms : register(b0, space3)
{
    // x: seconds since the game started; y, z: the window's size in pixels
    float4 TimeAndSize;
};

static const int BlobCount = 7;

float4 main(float2 texCoord : TEXCOORD0) : SV_Target0
{
    float time = TimeAndSize.x;
    float aspect = TimeAndSize.y / max(TimeAndSize.z, 1.0f);
    float2 position = float2((texCoord.x - 0.5f) * aspect, texCoord.y - 0.5f);

    float heat = 0.0f;
    for (int i = 0; i < BlobCount; i++)
    {
        float blob = (float)i;
        float2 center = float2(
            sin(time * (0.21f + blob * 0.05f) + blob * 1.7f) * 0.38f * aspect,
            sin(time * (0.27f + blob * 0.04f) + blob * 2.3f) * 0.38f);
        float radius = 0.07f + 0.025f * sin(time * 0.6f + blob);
        float2 offset = position - center;
        heat += radius * radius / max(dot(offset, offset), 0.0001f);
    }

    return float4(Palette(saturate(heat * 0.35f)), 1.0f);
}
