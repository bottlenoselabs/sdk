// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Vertices with a color, moved by a matrix. Their depth grows evenly with the distance, for DepthOutline.shader.cs
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class LinearDepthShader([VertexUniforms] Matrix4x4 camera, [FragmentUniforms] LinearDepthShader.Planes planes) : Shader
{
    public Varyings VertexMain(Vertex vertex)
    {
        Varyings output;
        output.Color = vertex.Color;
        output.Position = Vector4.Transform(new Vector4(vertex.Position, 1), camera);
        return output;
    }

    public Output FragmentMain(Varyings input)
    {
        Output output;
        output.Color = input.Color;
        output.Depth = GetLinearDepth(input.Position.Z);
        return output;
    }

    // A camera's depth changes a lot near it, and only a little far away
    private float GetLinearDepth(float depth)
    {
        var depthFromCenter = (depth * 2) - 1;
        var sum = planes.Far + planes.Near;
        var difference = planes.Far - planes.Near;
        var divisor = sum - (depthFromCenter * difference);
        var distance = 2 * planes.Near * planes.Far / divisor;
        return distance / planes.Far;
    }

    internal record struct Planes(float Near, float Far);

    internal record struct Vertex(Vector3 Position, Vector4 Color);

    internal struct Varyings
    {
        public Vector4 Color;

        [Position]
        public Vector4 Position;
    }

    internal struct Output
    {
        public Vector4 Color;

        [Depth]
        public float Depth;
    }
}
