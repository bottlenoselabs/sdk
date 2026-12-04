// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Draws lava over the whole window. Assetyard cooks it to Lava.shader
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../LavaUniforms.cs
#:include Palette.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using Lava;

internal sealed class LavaShader([FragmentUniforms] LavaUniforms uniforms) : Shader
{
    private const int BlobCount = 7;

    // A triangle that covers the whole window, from the vertex index alone, with texture coordinates from (0, 0) at the top left to
    // (1, 1) at the bottom right
    public Varyings VertexMain([VertexId] uint id)
    {
        var texCoord = new Vector2((id << 1) & 2, id & 2);
        return new Varyings
        {
            TexCoord = texCoord,
            Position = new Vector4((texCoord * new Vector2(2, -2)) + new Vector2(-1, 1), 0, 1)
        };
    }

    // Blobs of lava drifting around: each adds heat that falls off with distance, and the total heat picks a color from Palette
    public Vector4 FragmentMain(Varyings input)
    {
        var time = uniforms.Time;
        var aspect = uniforms.WindowSize.X / Max(uniforms.WindowSize.Y, 1);
        var position = (input.TexCoord - new Vector2(0.5f)) * new Vector2(aspect, 1);

        var heat = 0f;
        for (var blob = 0; blob < BlobCount; blob++)
        {
            var center = new Vector2(
                Sin((time * (0.21f + (blob * 0.05f))) + (blob * 1.7f)) * 0.38f * aspect,
                Sin((time * (0.27f + (blob * 0.04f))) + (blob * 2.3f)) * 0.38f);
            var radius = 0.07f + (0.025f * Sin((time * 0.6f) + blob));
            var offset = position - center;
            heat += radius * radius / Max(Dot(offset, offset), 0.0001f);
        }

        return new Vector4(Palette.GetColor(Saturate(heat * 0.35f)), 1);
    }

    // From the vertex shader to the fragment shader
    internal struct Varyings
    {
        public Vector2 TexCoord;

        [Position]
        public Vector4 Position;
    }
}
