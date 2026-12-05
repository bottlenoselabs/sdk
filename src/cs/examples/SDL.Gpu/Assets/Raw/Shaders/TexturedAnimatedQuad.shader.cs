// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Vertices with a texture, moved by a matrix, and with a color that the texture is multiplied with
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class TexturedAnimatedQuadShader(
    [VertexUniforms] Matrix4x4 transform,
    [FragmentUniforms] Vector4 color,
    Texture2D image) : Shader
{
    public Varyings VertexMain(Vertex vertex)
    {
        Varyings output;
        output.TexCoord = vertex.TexCoord;
        output.Position = Vector4.Transform(new Vector4(vertex.Position, 1), transform);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        return image.Sample(input.TexCoord) * color;
    }

    internal record struct Vertex(Vector3 Position, Vector2 TexCoord);

    internal struct Varyings
    {
        public Vector2 TexCoord;

        [Position]
        public Vector4 Position;
    }
}
