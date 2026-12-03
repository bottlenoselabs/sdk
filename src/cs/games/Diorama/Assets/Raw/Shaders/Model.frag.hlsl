// The material's color, lit by the sun, and by the sky from above and the ground from below
cbuffer Uniforms : register(b0, space3)
{
    // The same as FragmentUniforms in Uniforms.cs
    float4 BaseColor;
    float4 Emissive;
};

static const float3 SunDirection = normalize(float3(0.5f, 0.8f, 0.6f));
static const float3 SunColor = float3(1.6f, 1.5f, 1.3f);
static const float3 SkyColor = float3(0.45f, 0.55f, 0.7f);
static const float3 GroundColor = float3(0.2f, 0.18f, 0.15f);

float4 main(float3 normal : TEXCOORD0, float4 color : TEXCOORD1) : SV_Target0
{
    normal = normalize(normal);
    float3 light = SunColor * saturate(dot(normal, SunDirection)) + lerp(GroundColor, SkyColor, normal.y * 0.5f + 0.5f);
    float3 result = BaseColor.rgb * color.rgb * light + Emissive.rgb;
    // The window's colors are sRGB
    return float4(pow(saturate(result), 1.0f / 2.2f), 1.0f);
}
