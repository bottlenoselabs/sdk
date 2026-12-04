// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Vertices with a color, which are already where they should be in the window
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class PositionColorShader : Shader
{
    public Varyings VertexMain(Vertex vertex)
    {
        Varyings output;
        output.Color = vertex.Color;
        output.Position = new Vector4(vertex.Position, 1);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        return input.Color;
    }

    internal record struct Vertex(Vector3 Position, Vector4 Color);

    internal struct Varyings
    {
        public Vector4 Color;

        [Position]
        public Vector4 Position;
    }
}
