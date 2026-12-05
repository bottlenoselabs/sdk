// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Reads sprites from a storage buffer, and makes their vertices
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../Sprite.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using Examples.SDL.Gpu;

internal sealed class PullSpriteBatchShader(
    [VertexUniforms] Matrix4x4 camera,
    StorageBuffer<Sprite> sprites,
    Texture2D image) : Shader
{
    private const int VerticesPerSprite = 6;

    public Varyings VertexMain([VertexId] uint id)
    {
        var sprite = sprites[id / VerticesPerSprite];

        // Two triangles: corners 0, 1 and 2, then 3, 2 and 1
        var cornerIndex = id % VerticesPerSprite;
        if (cornerIndex > 3)
        {
            cornerIndex = VerticesPerSprite - cornerIndex;
        }

        // Top left, top right, bottom left, bottom right
        var corner = new Vector2(cornerIndex % 2, cornerIndex / 2);
        var position = new Vector4(sprite.GetPosition(corner), 1);

        Varyings output;
        output.TexCoord = sprite.GetTexCoord(corner);
        output.Color = sprite.Color;
        output.Position = Vector4.Transform(position, camera);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        return image.Sample(input.TexCoord) * input.Color;
    }

    internal struct Varyings
    {
        public Vector2 TexCoord;

        public Vector4 Color;

        [Position]
        public Vector4 Position;
    }
}
