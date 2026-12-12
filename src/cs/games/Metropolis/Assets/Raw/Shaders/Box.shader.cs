// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../BoxUniforms.cs
#:include ../../../BoxInstance.cs
#:include ../../../HazeUniforms.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using Metropolis;

internal sealed class BoxShader(
    [VertexUniforms] BoxUniforms scene,
    [FragmentUniforms] HazeUniforms haze,
    StorageBuffer<BoxInstance> boxes) : Shader
{
    public Varyings VertexMain(Vertex vertex, [InstanceId] uint id)
    {
        var box = boxes[id];
        var worldPosition = Vector4.Transform(vertex.Position, box.World);
        var normal = Normalize(Vector3.TransformNormal(vertex.Normal, box.World));

        var facingLight = Saturate(Dot(normal, scene.TowardLight.XYZ));
        var facingSky = (normal.Y * 0.5f) + 0.5f;
        var lightFromAround = Lerp(scene.GroundColor.XYZ, scene.SkyColor.XYZ, facingSky);
        var light = lightFromAround + (scene.LightColor.XYZ * facingLight);

        Varyings output;
        output.Color = new Vector4(box.Color.XYZ * light, 1);
        output.WorldPosition = worldPosition.XYZ;
        output.Position = Vector4.Transform(worldPosition, scene.ViewProjection);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        var fromEye = Distance(input.WorldPosition, haze.Eye);
        var shareOfSight = Saturate(fromEye / haze.SightDistance);
        var hazeShare = shareOfSight * shareOfSight;
        return new Vector4(Lerp(input.Color.XYZ, haze.Color, hazeShare), 1);
    }

    internal record struct Vertex(
        Vector3 Position,
        Vector3 Normal);

    internal struct Varyings
    {
        public Vector4 Color;

        public Vector3 WorldPosition;

        [Position]
        public Vector4 Position;
    }
}
