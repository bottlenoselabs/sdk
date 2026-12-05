// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Vertices with a texture and a color, moved by a matrix
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class TexturedQuadColorShader([VertexUniforms] Matrix4x4 camera, Texture2D image) : Shader
{
    public Varyings VertexMain(Vertex vertex)
    {
        Varyings output;
        output.TexCoord = vertex.TexCoord;
        output.Color = vertex.Color;
        output.Position = Vector4.Transform(vertex.Position, camera);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        return image.Sample(input.TexCoord) * input.Color;
    }

    internal record struct Vertex(
        Vector4 Position,
        Vector2 TexCoord,
        Vector4 Color);

    internal struct Varyings
    {
        public Vector2 TexCoord;

        public Vector4 Color;

        [Position]
        public Vector4 Position;
    }
}
