// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class TexturedQuadArrayShader(Texture2DArray images) : Shader
{
    public Varyings VertexMain(Vertex vertex)
    {
        Varyings output;
        output.TexCoord = vertex.TexCoord;
        output.Position = new Vector4(vertex.Position, 1);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        var layer = input.TexCoord.Y > 0.5f ? 1u : 0u;
        return images.Sample(input.TexCoord, layer);
    }

    internal record struct Vertex(Vector3 Position, Vector2 TexCoord);

    internal struct Varyings
    {
        public Vector2 TexCoord;

        [Position]
        public Vector4 Position;
    }
}
