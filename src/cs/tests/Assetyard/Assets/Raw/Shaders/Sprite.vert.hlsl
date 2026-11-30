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
