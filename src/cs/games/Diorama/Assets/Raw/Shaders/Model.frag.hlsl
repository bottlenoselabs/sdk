// The material's color, texture and normal map, lit by the sun, and by the sky from above and the ground from below
cbuffer Uniforms : register(b0, space3)
{
    // The same as FragmentUniforms in Uniforms.cs
    float4 BaseColor;
    float4 Emissive;
    float AlphaCutoff;
    float NormalScale;
};

Texture2D BaseColorTexture : register(t0, space2);
SamplerState BaseColorSampler : register(s0, space2);
Texture2D EmissiveTexture : register(t1, space2);
SamplerState EmissiveSampler : register(s1, space2);
Texture2D NormalTexture : register(t2, space2);
SamplerState NormalSampler : register(s2, space2);

static const float3 SunDirection = normalize(float3(0.5f, 0.8f, 0.6f));
static const float3 SunColor = float3(1.6f, 1.5f, 1.3f);
static const float3 SkyColor = float3(0.45f, 0.55f, 0.7f);
static const float3 GroundColor = float3(0.2f, 0.18f, 0.15f);

// Turns the normal as the normal map says. Which way the texture's right and down are on the surface comes from the pixels next to this one
float3 ApplyNormalMap(float3 normal, float3 position, float2 texCoord)
{
    float3 bump = NormalTexture.Sample(NormalSampler, texCoord).xyz * 2.0f - 1.0f;
    bump.xy *= NormalScale;

    float3 acrossX = cross(normal, ddy(position));
    float3 acrossY = cross(ddx(position), normal);
    float2 texCoordX = ddx(texCoord);
    float2 texCoordY = ddy(texCoord);
    float3 right = acrossX * texCoordX.x + acrossY * texCoordY.x;
    float3 down = acrossX * texCoordX.y + acrossY * texCoordY.y;
    // Both 0 for a surface without a UV map, which stays as it is
    float scale = rsqrt(max(max(dot(right, right), dot(down, down)), 1e-30f));
    return normalize((right * bump.x - down * bump.y) * scale + normal * bump.z);
}

float4 main(float3 normal : TEXCOORD0, float4 color : TEXCOORD1, float2 texCoord : TEXCOORD2, float3 position : TEXCOORD3) : SV_Target0
{
    normal = ApplyNormalMap(normalize(normal), position, texCoord);
    float4 baseColor = BaseColor * color * BaseColorTexture.Sample(BaseColorSampler, texCoord);
    if (baseColor.a < AlphaCutoff)
    {
        discard;
    }

    float3 light = SunColor * saturate(dot(normal, SunDirection)) + lerp(GroundColor, SkyColor, normal.y * 0.5f + 0.5f);
    float3 result = baseColor.rgb * light + Emissive.rgb * EmissiveTexture.Sample(EmissiveSampler, texCoord).rgb;
    // The window's colors are sRGB
    return float4(pow(saturate(result), 1.0f / 2.2f), 1.0f);
}
