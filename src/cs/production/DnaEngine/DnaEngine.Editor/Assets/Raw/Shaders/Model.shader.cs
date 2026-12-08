// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Draws the parts of a model in the model viewer, with their materials. Assetyard cooks it to Model.shader, which is committed: cook it again
// after a change, as CONTRIBUTING.md says
#:project ../../../../../Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../ModelUniforms.cs
#:include Joint.cs
#:include LitSurface.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed class ModelShader(
    [VertexUniforms] ModelVertexUniforms part,
    [FragmentUniforms] ModelFragmentUniforms material,
    StorageBuffer<Joint> joints,
    StorageBuffer<ModelShader.MorphOffset> morphOffsets,
    Texture2D baseColorTexture,
    Texture2D emissiveTexture,
    Texture2D normalTexture,
    Texture2D metallicRoughnessTexture,
    Texture2D occlusionTexture) : Shader
{
    private const int JointsPerVertex = 4;

    // Moves a vertex by the pose's morph targets and joints, then to where the model is on the screen
    public Varyings VertexMain(Vertex vertex)
    {
        // For a vertex without morph targets, it's 0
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
        // NormalTransform only turns, so it's right for positions too
        output.WorldPosition = Vector3.Transform(position, part.NormalTransform);
        output.Position = Vector4.Transform(position, part.Transform);
        return output;
    }

    // The material's textures and values, lit by the sun, and by the sky from above and the ground from below
    public Vector4 FragmentMain(Varyings input)
    {
        var normal = GetNormal(input);
        var baseColor = material.BaseColor * input.Color * baseColorTexture.Sample(input.TexCoord);
        if (baseColor.W < material.AlphaCutoff)
        {
            Discard();
        }

        // glTF has roughness in green and metallic in blue
        var metallicRoughness = metallicRoughnessTexture.Sample(input.TexCoord);
        var roughness = material.Roughness * metallicRoughness.Y;
        var metallic = material.Metallic * metallicRoughness.Z;
        var surface = LitSurface.Create(
            normal,
            baseColor.XYZ,
            metallic,
            roughness);

        var directionToCamera = Normalize(material.CameraPosition - input.WorldPosition);
        var sunLight = surface.GetSunLight(directionToCamera);
        var surroundingLight = surface.GetSurroundingLight(directionToCamera);

        // Creases get less light from all around, but not less sun
        var occlusionSample = occlusionTexture.Sample(input.TexCoord).X;
        var occlusion = Lerp(1, occlusionSample, material.OcclusionStrength);
        var emissive = material.Emissive.XYZ * emissiveTexture.Sample(input.TexCoord).XYZ;
        var light = sunLight + (surroundingLight * occlusion) + emissive;

        // The window's colors are sRGB
        var color = Pow(Saturate(light), new Vector3(1 / 2.2f));
        var opacity = Max(baseColor.W, material.MinimumOpacity);
        return new Vector4(color, opacity);
    }

    // A mix of the joints that move the vertex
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

    // Turns the surface's normal as the normal map says. Vertices don't have which way the texture's right and down are on the surface, so
    // that comes from the pixels next to this one: how far the position and the texture coordinates move from each to the next
    private Vector3 GetNormal(Varyings input)
    {
        var surfaceNormal = Normalize(input.Normal);

        // At right angles to the surface's normal, and to the step down or right on the screen
        var acrossStepDown = Cross(surfaceNormal, Ddy(input.WorldPosition));
        var acrossStepRight = Cross(Ddx(input.WorldPosition), surfaceNormal);
        var texCoordStepRight = Ddx(input.TexCoord);
        var texCoordStepDown = Ddy(input.TexCoord);
        var textureRight = (acrossStepDown * texCoordStepRight.X) + (acrossStepRight * texCoordStepDown.X);
        var textureDown = (acrossStepDown * texCoordStepRight.Y) + (acrossStepRight * texCoordStepDown.Y);

        // Both are 0 for a surface without a UV map, which stays as it is
        var longestSquared = Max(Dot(textureRight, textureRight), Dot(textureDown, textureDown));
        var longest = Sqrt(Max(longestSquared, 1e-30f));

        // A normal map has directions from -1 to 1 as colors from 0 to 1. Only their sideways part, in red and green: compressed normal maps
        // (BC5) have no blue. How far up a direction points follows from it, since its length is 1. Green goes up, and the texture's
        // coordinates down
        var mapColor = normalTexture.Sample(input.TexCoord).XY;
        var mapSideways = (mapColor * 2) - Vector2.One;
        // Compression can make the sideways part a little longer than 1
        var mapSidewaysSquared = Dot(mapSideways, mapSideways);
        var mapUp = Sqrt(Saturate(1 - mapSidewaysSquared));
        var mapSlope = mapSideways * material.NormalScale;
        var slope = (textureRight * mapSlope.X) - (textureDown * mapSlope.Y);
        var normal = (slope / longest) + (surfaceNormal * mapUp);
        return Normalize(normal);
    }

    // GpuModelVertex's fields
    internal record struct Vertex(
        Vector3 Position,
        Vector3 Normal,
        Vector2 TexCoord,
        Vector4 Color,
        UInt4 Joints,
        Vector4 Weights,
        uint MorphVertex);

    // How far a pose's morph targets move a vertex
    internal record struct MorphOffset(Vector3 Position, Vector3 Normal);

    // From the vertex shader to the fragment shader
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
