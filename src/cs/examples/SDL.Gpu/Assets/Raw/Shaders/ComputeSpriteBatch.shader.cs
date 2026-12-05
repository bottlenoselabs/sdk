// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Makes the four vertices of each sprite
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../Sprite.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using Examples.SDL.Gpu;

internal sealed class ComputeSpriteBatchShader(
    StorageBuffer<Sprite> sprites,
    WritableStorageBuffer<ComputeSpriteBatchShader.Vertex> vertices) : Shader
{
    // Runs once for each sprite
    [ThreadsPerGroup(64)]
    public void ComputeMain([ThreadId] uint id)
    {
        var sprite = sprites[id];
        for (var i = 0u; i < 4; i++)
        {
            // Top left, top right, bottom left, bottom right
            var corner = new Vector2(i % 2, i / 2);

            Vertex vertex;
            vertex.Position = new Vector4(sprite.GetPosition(corner), 1);
            vertex.TexCoord = sprite.GetTexCoord(corner);
            vertex.Color = sprite.Color;
            vertices[(id * 4) + i] = vertex;
        }
    }

    // The same as VertexPositionTextureColor.cs
    internal struct Vertex
    {
        public Vector4 Position;
        public Vector2 TexCoord;
        public Vector4 Color;
    }
}
