// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

#:project ../../../../../Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../ModelUniforms.cs
#:include Joint.cs
#:include ArrivingLight.cs
#:include LitSurface.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed class ModelShader(
    [VertexUniforms] ModelVertexUniforms part,
    [FragmentUniforms] ModelFragmentUniforms material,
    [FragmentUniforms] ModelLightingUniforms lighting,
    StorageBuffer<Joint> joints,
    StorageBuffer<ModelShader.MorphOffset> morphOffsets,
    StorageBuffer<ModelLight> lights,
    Texture2D baseColorTexture,
    Texture2D emissiveTexture,
    Texture2D normalTexture,
    Texture2D metallicRoughnessTexture,
    Texture2D occlusionTexture) : Shader
{
    private const int JointsPerVertex = 4;

    public Varyings VertexMain(Vertex vertex)
    {
        var morphOffset = morphOffsets[part.FirstMorphVertex + vertex.MorphVertex];
        var restPosition = vertex.Position + morphOffset.Position;
        var restNormal = vertex.Normal + morphOffset.Normal;

        var joint = GetJoint(vertex);
        var position = joint.TransformPosition(restPosition);
        var normal = Normalize(joint.TransformNormal(restNormal));

        Varyings output;
        output.Normal = Vector3.TransformNormal(normal, part.NormalTransform);
        output.Color = vertex.Color;
        output.TexCoord = vertex.TexCoord;
        output.WorldPosition = Vector3.Transform(position, part.World);
        output.Position = Vector4.Transform(position, part.WorldViewProjection);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        var normal = GetNormal(input);
        var baseColor = material.BaseColor * input.Color * baseColorTexture.Sample(input.TexCoord);
        if (baseColor.W < material.AlphaCutoff)
        {
            Discard();
        }

        var metallicRoughness = metallicRoughnessTexture.Sample(input.TexCoord);
        var roughness = material.Roughness * metallicRoughness.Y;
        var metallic = material.Metallic * metallicRoughness.Z;
        var surface = LitSurface.Create(
            normal,
            baseColor.XYZ,
            metallic,
            roughness);

        var directionToCamera = Normalize(material.CameraPosition - input.WorldPosition);
        var directLight = GetDirectLight(surface, input.WorldPosition, directionToCamera);
        var surroundingLight = surface.GetSurroundingLight(directionToCamera, lighting.SkyColor, lighting.GroundColor);

        var occlusionSample = occlusionTexture.Sample(input.TexCoord).X;
        var occlusion = Lerp(1, occlusionSample, material.OcclusionStrength);
        var emissive = material.Emissive.XYZ * emissiveTexture.Sample(input.TexCoord).XYZ;
        var light = directLight + (surroundingLight * occlusion) + emissive;

        var color = Pow(Saturate(light), new Vector3(1 / 2.2f));
        var opacity = Max(baseColor.W, material.MinimumOpacity);
        return new Vector4(color, opacity);
    }

    internal Vector3 GetDirectLight(
        LitSurface surface,
        Vector3 surfacePosition,
        Vector3 directionToCamera)
    {
        var directLight = Vector3.Zero;
        for (var i = 0u; i < lighting.LightCount; i++)
        {
            var arrivingLight = ArrivingLight.Create(lights[i], surfacePosition);
            directLight += surface.GetLight(arrivingLight, directionToCamera);
        }

        return directLight;
    }

    private Joint GetJoint(Vertex vertex)
    {
        var mixed = new Joint();
        for (var i = 0; i < JointsPerVertex; i++)
        {
            var joint = joints[part.FirstJoint + vertex.Joints[i]];
            var weight = vertex.Weights[i];
            mixed.X += joint.X * weight;
            mixed.Y += joint.Y * weight;
            mixed.Z += joint.Z * weight;
        }

        return mixed;
    }

    private Vector3 GetNormal(Varyings input)
    {
        var surfaceNormal = Normalize(input.Normal);

        var acrossStepDown = Cross(surfaceNormal, Ddy(input.WorldPosition));
        var acrossStepRight = Cross(Ddx(input.WorldPosition), surfaceNormal);
        var texCoordStepRight = Ddx(input.TexCoord);
        var texCoordStepDown = Ddy(input.TexCoord);
        var textureRight = (acrossStepDown * texCoordStepRight.X) + (acrossStepRight * texCoordStepDown.X);
        var textureDown = (acrossStepDown * texCoordStepRight.Y) + (acrossStepRight * texCoordStepDown.Y);

        var longestSquared = Max(Dot(textureRight, textureRight), Dot(textureDown, textureDown));
        var longest = Sqrt(Max(longestSquared, 1e-30f));

        var mapColor = normalTexture.Sample(input.TexCoord).XY;
        var mapSideways = (mapColor * 2) - Vector2.One;
        var mapSidewaysSquared = Dot(mapSideways, mapSideways);
        var mapUp = Sqrt(Saturate(1 - mapSidewaysSquared));
        var mapSlope = mapSideways * material.NormalScale;
        var slope = (textureRight * mapSlope.X) - (textureDown * mapSlope.Y);
        var normal = (slope / longest) + (surfaceNormal * mapUp);
        return Normalize(normal);
    }

    internal record struct Vertex(
        Vector3 Position,
        Vector3 Normal,
        Vector2 TexCoord,
        Vector4 Color,
        UInt4 Joints,
        Vector4 Weights,
        uint MorphVertex);

    internal record struct MorphOffset(Vector3 Position, Vector3 Normal);

    internal struct Varyings
    {
        public Vector3 Normal;

        public Vector4 Color;

        public Vector2 TexCoord;

        public Vector3 WorldPosition;

        [Position]
        public Vector4 Position;
    }
}
