// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// The inside of a cube around the camera, with a texture that has its six sides
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class SkyboxShader([VertexUniforms] Matrix4x4 camera, TextureCube sky) : Shader
{
    public Varyings VertexMain(Vertex vertex)
    {
        Varyings output;

        // The cube's center is at (0, 0, 0)
        output.Direction = vertex.Position;
        output.Position = Vector4.Transform(new Vector4(vertex.Position, 1), camera);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        return sky.Sample(input.Direction);
    }

    internal record struct Vertex(Vector3 Position);

    internal struct Varyings
    {
        public Vector3 Direction;

        [Position]
        public Vector4 Position;
    }
}
