#include "Colors.hlsli"

cbuffer Transform : register(b0, space1)
{
    float4x4 ViewProjection;
};

struct Wave
{
    float3 Direction;
    float Speed;
    float2 Size;
};

// Fields of all kinds, for their sizes: 64 + 48 (the padding after each row) + 2 * 32 - 8 = 168 bytes
cbuffer Waves : register(b1, space1)
{
    float4x4 WaveTransform;
    row_major float3x3 WaveRotation;
    Wave AllWaves[2];
};

Texture2D<float4> Texture : register(t0, space2);
SamplerState Sampler : register(s0, space2);

struct Varyings
{
    float2 TexCoord : TEXCOORD0;
    float4 Position : SV_Position;
};

Varyings VertexMain(float3 position : TEXCOORD0, float2 texCoord : TEXCOORD1)
{
    Varyings output;
    output.TexCoord = texCoord;
    output.Position = mul(ViewProjection, mul(WaveTransform, float4(mul(WaveRotation, position) + AllWaves[1].Direction, 1.0f)));
    return output;
}

float4 FragmentMain(Varyings input) : SV_Target0
{
    return Texture.Sample(Sampler, input.TexCoord) * Tint();
}
