// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Draws the outpost's blocks, lit from above. Assetyard cooks it to Scene.shader
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../SceneUniforms.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using Outpost;

internal sealed class SceneShader([VertexUniforms] SceneUniforms uniforms) : Shader
{
    // Faces that don't face the light still get some, as if from the room's walls
    private const float AmbientLight = 0.35f;

    public Varyings VertexMain(Vertex vertex)
    {
        Varyings output;
        output.Normal = vertex.Normal;
        output.Color = vertex.Color;
        output.Position = Vector4.Transform(new Vector4(vertex.Position, 1), uniforms.ViewProjection);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        var towardLight = Normalize(new Vector3(0.4f, 1, 0.6f));
        var facingLight = Saturate(Dot(Normalize(input.Normal), towardLight));
        var light = AmbientLight + ((1 - AmbientLight) * facingLight);
        return new Vector4(input.Color.XYZ * light, input.Color.W);
    }

    // SceneVertex's fields
    internal record struct Vertex(
        Vector3 Position,
        Vector3 Normal,
        Vector4 Color);

    // From the vertex shader to the fragment shader
    internal struct Varyings
    {
        public Vector3 Normal;
        public Vector4 Color;

        [Position]
        public Vector4 Position;
    }
}
