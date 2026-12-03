// A part of a model: GpuModelVertex's fields, moved to where the part is on the screen
cbuffer Uniforms : register(b0, space1)
{
    // The same as VertexUniforms in Uniforms.cs
    float4x4 Transform;
    float4x4 NormalTransform;
};

struct Input
{
    float3 Position : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float2 TexCoord : TEXCOORD2;
    float4 Color : TEXCOORD3;
};

struct Output
{
    float3 Normal : TEXCOORD0;
    float4 Color : TEXCOORD1;
    float4 Position : SV_Position;
};

Output main(Input input)
{
    Output output;
    output.Normal = mul(NormalTransform, float4(input.Normal, 0.0f)).xyz;
    output.Color = input.Color;
    output.Position = mul(Transform, float4(input.Position, 1.0f));
    return output;
}
