// The material's textures and values, lit by the sun, and by the sky from above and the ground from below
cbuffer Uniforms : register(b0, space3)
{
    // The same as FragmentUniforms in ModelUniforms.cs
    float4 BaseColor;
    float4 Emissive;
    float3 CameraPosition;
    float AlphaCutoff;
    float NormalScale;
    float Metallic;
    float Roughness;
    float OcclusionStrength;
    float MinimumOpacity;
};

Texture2D BaseColorTexture : register(t0, space2);
SamplerState BaseColorSampler : register(s0, space2);
Texture2D EmissiveTexture : register(t1, space2);
SamplerState EmissiveSampler : register(s1, space2);
Texture2D NormalTexture : register(t2, space2);
SamplerState NormalSampler : register(s2, space2);
Texture2D MetallicRoughnessTexture : register(t3, space2);
SamplerState MetallicRoughnessSampler : register(s3, space2);
Texture2D OcclusionTexture : register(t4, space2);
SamplerState OcclusionSampler : register(s4, space2);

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

// The light from the sky and the ground, from one direction
float3 GetSurroundings(float3 direction)
{
    return lerp(GroundColor, SkyColor, direction.y * 0.5f + 0.5f);
}

// How much of the sun the surface mirrors (GGX): a small bright spot when it's smooth, a large dim one when it's rough
float3 GetSunReflection(float3 normal, float3 toCamera, float3 reflectance, float roughness)
{
    float3 halfway = normalize(SunDirection + toCamera);
    float a = roughness * roughness;
    float spread = saturate(dot(normal, halfway));
    spread = spread * spread * (a * a - 1.0f) + 1.0f;
    float k = a * 0.5f;
    float shadowing = (saturate(dot(normal, SunDirection)) * (1.0f - k) + k) * (saturate(dot(normal, toCamera)) * (1.0f - k) + k);
    float3 fresnel = reflectance + (1.0f - reflectance) * pow(1.0f - saturate(dot(toCamera, halfway)), 5.0f);
    return fresnel * (a * a / (spread * spread)) * 0.25f / shadowing;
}

float4 main(float3 normal : TEXCOORD0, float4 color : TEXCOORD1, float2 texCoord : TEXCOORD2, float3 position : TEXCOORD3) : SV_Target0
{
    normal = ApplyNormalMap(normalize(normal), position, texCoord);
    float4 baseColor = BaseColor * color * BaseColorTexture.Sample(BaseColorSampler, texCoord);
    if (baseColor.a < AlphaCutoff)
    {
        discard;
    }

    // glTF has roughness in green and metallic in blue
    float2 surface = MetallicRoughnessTexture.Sample(MetallicRoughnessSampler, texCoord).gb;
    float roughness = clamp(Roughness * surface.x, 0.05f, 1.0f);
    float metallic = Metallic * surface.y;
    float occlusion = lerp(1.0f, OcclusionTexture.Sample(OcclusionSampler, texCoord).r, OcclusionStrength);

    // Metals only mirror, in their own color. Everything else mirrors a little, and scatters the rest
    float3 scattered = baseColor.rgb * (1.0f - metallic);
    float3 reflectance = lerp(0.04f, baseColor.rgb, metallic);
    float3 toCamera = normalize(CameraPosition - position);
    float3 sun = SunColor * saturate(dot(normal, SunDirection));
    float3 mirrored = GetSurroundings(lerp(reflect(-toCamera, normal), normal, roughness));
    float3 result = sun * (scattered + GetSunReflection(normal, toCamera, reflectance, roughness));
    // Creases get less light from all around, but not less sun
    result += occlusion * (scattered * GetSurroundings(normal) + reflectance * mirrored);
    result += Emissive.rgb * EmissiveTexture.Sample(EmissiveSampler, texCoord).rgb;
    // The window's colors are sRGB
    return float4(pow(saturate(result), 1.0f / 2.2f), max(baseColor.a, MinimumOpacity));
}
