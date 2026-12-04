// Draws ImGui's text, shapes and images
cbuffer VertexUniforms : register(b0, space1)
{
    float2 Scale;
    float2 Translation;
};

cbuffer FragmentUniforms : register(b0, space3)
{
    // 1 for an sRGB texture, which the GPU makes linear when it's read. ImGui's colors, and the window's, aren't linear
    uint IsLinear;
};

// Text, shapes and images all come from a texture; shapes use a white pixel
Texture2D<float4> Texture : register(t0, space2);
SamplerState Sampler : register(s0, space2);

struct Input
{
    float2 Position : TEXCOORD0;
    float2 TexCoord : TEXCOORD1;
    float4 Color : TEXCOORD2;
};

// From the vertex shader to the fragment shader
struct Varyings
{
    float4 Color : TEXCOORD0;
    float2 TexCoord : TEXCOORD1;
    float4 Position : SV_Position;
};

// From ImGui's coordinates (the window's, with the origin at the top left) to the screen's
Varyings VertexMain(Input input)
{
    Varyings output;
    output.Color = input.Color;
    output.TexCoord = input.TexCoord;
    output.Position = float4(input.Position * Scale + Translation, 0.0f, 1.0f);
    output.Position.y = -output.Position.y;
    return output;
}

float3 ToSrgb(float3 color)
{
    return lerp(1.055f * pow(color, 1.0f / 2.4f) - 0.055f, color * 12.92f, step(color, 0.0031308f));
}

float4 FragmentMain(Varyings input) : SV_Target0
{
    float4 color = Texture.Sample(Sampler, input.TexCoord);
    if (IsLinear != 0)
    {
        color.rgb = ToSrgb(saturate(color.rgb));
    }

    return input.Color * color;
}
