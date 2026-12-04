#include "Colors.hlsli"

cbuffer Transform : register(b0, space1)
{
    float4x4 ViewProjection;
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
    output.Position = mul(ViewProjection, float4(position, 1.0f));
    return output;
}

float4 FragmentMain(Varyings input) : SV_Target0
{
    return Texture.Sample(Sampler, input.TexCoord) * Tint();
}
