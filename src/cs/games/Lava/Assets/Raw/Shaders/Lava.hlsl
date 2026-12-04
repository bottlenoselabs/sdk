// Draws lava over the whole window
#include "Palette.hlsli"

cbuffer FragmentUniforms : register(b0, space3)
{
    // x: seconds since the game started; y, z: the window's size in pixels
    float4 TimeAndSize;
};

static const int BlobCount = 7;

// From the vertex shader to the fragment shader
struct Varyings
{
    float2 TexCoord : TEXCOORD0;
    float4 Position : SV_Position;
};

// A triangle that covers the whole window, from the vertex index alone, with texture coordinates from (0, 0) at the top left to
// (1, 1) at the bottom right
Varyings VertexMain(uint id : SV_VertexID)
{
    float2 texCoord = float2((id << 1) & 2, id & 2);
    Varyings output;
    output.TexCoord = texCoord;
    output.Position = float4(texCoord * float2(2.0f, -2.0f) + float2(-1.0f, 1.0f), 0.0f, 1.0f);
    return output;
}

// Blobs of lava drifting around: each adds heat that falls off with distance, and the total heat picks a color from Palette
float4 FragmentMain(Varyings input) : SV_Target0
{
    float time = TimeAndSize.x;
    float aspect = TimeAndSize.y / max(TimeAndSize.z, 1.0f);
    float2 position = float2((input.TexCoord.x - 0.5f) * aspect, input.TexCoord.y - 0.5f);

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
