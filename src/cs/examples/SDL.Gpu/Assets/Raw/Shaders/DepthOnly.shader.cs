// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Vertices that are moved by a matrix, and only have a depth
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class DepthOnlyShader([VertexUniforms] Matrix4x4 camera) : Shader
{
    public Vector4 VertexMain(Vertex vertex)
    {
        return Vector4.Transform(new Vector4(vertex.Position, 1), camera);
    }

    // The GPU writes the depth by itself, and there's no color
    public void FragmentMain()
    {
    }

    internal record struct Vertex(Vector3 Position);
}
