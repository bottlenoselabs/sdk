// ImGui's text, shapes and images. They all come from a texture; shapes use a white pixel
Texture2D<float4> Texture : register(t0, space2);
SamplerState Sampler : register(s0, space2);

cbuffer Uniforms : register(b0, space3)
{
    // 1 for an sRGB texture, which the GPU makes linear when it's read. ImGui's colors, and the window's, aren't linear
    uint IsLinear;
};

struct Input
{
    float4 Color : TEXCOORD0;
    float2 TexCoord : TEXCOORD1;
};

float3 ToSrgb(float3 color)
{
    return lerp(1.055f * pow(color, 1.0f / 2.4f) - 0.055f, color * 12.92f, step(color, 0.0031308f));
}

float4 main(Input input) : SV_Target0
{
    float4 color = Texture.Sample(Sampler, input.TexCoord);
    if (IsLinear != 0)
    {
        color.rgb = ToSrgb(saturate(color.rgb));
    }

    return input.Color * color;
}
