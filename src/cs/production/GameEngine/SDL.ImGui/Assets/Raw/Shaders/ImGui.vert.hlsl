// ImGui's vertices, from its coordinates (the window's, with the origin at the top left) to the screen's
cbuffer Uniforms : register(b0, space1)
{
    float2 Scale;
    float2 Translation;
};

struct Input
{
    float2 Position : TEXCOORD0;
    float2 TexCoord : TEXCOORD1;
    float4 Color : TEXCOORD2;
};

struct Output
{
    float4 Color : TEXCOORD0;
    float2 TexCoord : TEXCOORD1;
    float4 Position : SV_Position;
};

Output main(Input input)
{
    Output output;
    output.Color = input.Color;
    output.TexCoord = input.TexCoord;
    output.Position = float4(input.Position * Scale + Translation, 0.0f, 1.0f);
    output.Position.y = -output.Position.y;
    return output;
}
