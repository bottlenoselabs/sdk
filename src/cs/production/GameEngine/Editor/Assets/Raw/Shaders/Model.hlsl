// Draws the parts of a model, with their materials
ByteAddressBuffer Joints : register(t0, space0);
ByteAddressBuffer MorphOffsets : register(t1, space0);

cbuffer VertexUniforms : register(b0, space1)
{
    // The same as VertexUniforms in ModelUniforms.cs
    float4x4 Transform;
    float4x4 NormalTransform;
    uint FirstJoint;
    uint FirstMorphVertex;
};

cbuffer FragmentUniforms : register(b0, space3)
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

struct Input
{
    float3 Position : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float2 TexCoord : TEXCOORD2;
    float4 Color : TEXCOORD3;
    uint4 Joints : TEXCOORD4;
    float4 Weights : TEXCOORD5;
    uint MorphVertex : TEXCOORD6;
};

// From the vertex shader to the fragment shader
struct Varyings
{
    float3 Normal : TEXCOORD0;
    float4 Color : TEXCOORD1;
    float2 TexCoord : TEXCOORD2;
    float3 WorldPosition : TEXCOORD3;
    float4 Position : SV_Position;
};

// The rows of a joint's matrix: 48 bytes
float3x4 LoadJoint(uint index)
{
    uint address = (FirstJoint + index) * 48;
    return float3x4(asfloat(Joints.Load4(address)), asfloat(Joints.Load4(address + 16)), asfloat(Joints.Load4(address + 32)));
}

// A part of a model: GpuModelVertex's fields, moved by the pose's morph targets and joints, then to where the model is on the screen
Varyings VertexMain(Input input)
{
    // For a vertex without morph targets, it's 0
    uint address = (FirstMorphVertex + input.MorphVertex) * 24;
    input.Position += asfloat(MorphOffsets.Load3(address));
    input.Normal += asfloat(MorphOffsets.Load3(address + 12));

    float3x4 joint = LoadJoint(input.Joints.x) * input.Weights.x + LoadJoint(input.Joints.y) * input.Weights.y +
                     LoadJoint(input.Joints.z) * input.Weights.z + LoadJoint(input.Joints.w) * input.Weights.w;
    float3 position = mul(joint, float4(input.Position, 1.0f));
    // Normals stay at right angles to a stretched surface with the matrix's cofactors
    float3 normal = float3(
        dot(cross(joint[1].xyz, joint[2].xyz), input.Normal),
        dot(cross(joint[2].xyz, joint[0].xyz), input.Normal),
        dot(cross(joint[0].xyz, joint[1].xyz), input.Normal));

    Varyings output;
    output.Normal = mul(NormalTransform, float4(normalize(normal), 0.0f)).xyz;
    output.Color = input.Color;
    output.TexCoord = input.TexCoord;
    // NormalTransform only turns, so it's right for positions too
    output.WorldPosition = mul(NormalTransform, float4(position, 1.0f)).xyz;
    output.Position = mul(Transform, float4(position, 1.0f));
    return output;
}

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

// The material's textures and values, lit by the sun, and by the sky from above and the ground from below
float4 FragmentMain(Varyings input) : SV_Target0
{
    float3 normal = ApplyNormalMap(normalize(input.Normal), input.WorldPosition, input.TexCoord);
    float4 baseColor = BaseColor * input.Color * BaseColorTexture.Sample(BaseColorSampler, input.TexCoord);
    if (baseColor.a < AlphaCutoff)
    {
        discard;
    }

    // glTF has roughness in green and metallic in blue
    float2 surface = MetallicRoughnessTexture.Sample(MetallicRoughnessSampler, input.TexCoord).gb;
    float roughness = clamp(Roughness * surface.x, 0.05f, 1.0f);
    float metallic = Metallic * surface.y;
    float occlusion = lerp(1.0f, OcclusionTexture.Sample(OcclusionSampler, input.TexCoord).r, OcclusionStrength);

    // Metals only mirror, in their own color. Everything else mirrors a little, and scatters the rest
    float3 scattered = baseColor.rgb * (1.0f - metallic);
    float3 reflectance = lerp(0.04f, baseColor.rgb, metallic);
    float3 toCamera = normalize(CameraPosition - input.WorldPosition);
    float3 sun = SunColor * saturate(dot(normal, SunDirection));
    float3 mirrored = GetSurroundings(lerp(reflect(-toCamera, normal), normal, roughness));
    float3 result = sun * (scattered + GetSunReflection(normal, toCamera, reflectance, roughness));
    // Creases get less light from all around, but not less sun
    result += occlusion * (scattered * GetSurroundings(normal) + reflectance * mirrored);
    result += Emissive.rgb * EmissiveTexture.Sample(EmissiveSampler, input.TexCoord).rgb;
    // The window's colors are sRGB
    return float4(pow(saturate(result), 1.0f / 2.2f), max(baseColor.a, MinimumOpacity));
}
