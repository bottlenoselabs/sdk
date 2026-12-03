// A part of a model: GpuModelVertex's fields, moved by the pose's morph targets and joints, then to where the model is on the screen
ByteAddressBuffer Joints : register(t0, space0);
ByteAddressBuffer MorphOffsets : register(t1, space0);

cbuffer Uniforms : register(b0, space1)
{
    // The same as VertexUniforms in ModelUniforms.cs
    float4x4 Transform;
    float4x4 NormalTransform;
    uint FirstJoint;
    uint FirstMorphVertex;
};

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

struct Output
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

Output main(Input input)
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

    Output output;
    output.Normal = mul(NormalTransform, float4(normalize(normal), 0.0f)).xyz;
    output.Color = input.Color;
    output.TexCoord = input.TexCoord;
    // NormalTransform only turns, so it's right for positions too
    output.WorldPosition = mul(NormalTransform, float4(position, 1.0f)).xyz;
    output.Position = mul(Transform, float4(position, 1.0f));
    return output;
}
