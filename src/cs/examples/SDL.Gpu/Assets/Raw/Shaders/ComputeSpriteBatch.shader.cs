// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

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
    [ThreadsPerGroup(64)]
    public void ComputeMain([ThreadId] uint id)
    {
        var sprite = sprites[id];
        for (var i = 0u; i < 4; i++)
        {
            var corner = new Vector2(i % 2, i / 2);

            Vertex vertex;
            vertex.Position = new Vector4(sprite.GetPosition(corner), 1);
            vertex.TexCoord = sprite.GetTexCoord(corner);
            vertex.Color = sprite.Color;
            vertices[(id * 4) + i] = vertex;
        }
    }

    internal struct Vertex
    {
        public Vector4 Position;
        public Vector2 TexCoord;
        public Vector4 Color;
    }
}
