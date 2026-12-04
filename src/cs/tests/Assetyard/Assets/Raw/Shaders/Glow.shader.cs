// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// The shader of bottlenoselabs.Assetyard.Shaders' README
#:package bottlenoselabs.Assetyard.Shaders@*-*
#:property OutputType=Library
#:include ../../GlowUniforms.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

public sealed class GlowShader([FragmentUniforms] GlowUniforms uniforms) : Shader
{
    public struct Varyings
    {
        public Vector2 TexCoord;
        [Position] public Vector4 Position;
    }

    // A triangle that covers the whole window
    public Varyings VertexMain([VertexId] uint id)
    {
        var texCoord = new Vector2((id << 1) & 2, id & 2);
        return new Varyings
        {
            TexCoord = texCoord,
            Position = new Vector4((texCoord * new Vector2(2, -2)) + new Vector2(-1, 1), 0, 1)
        };
    }

    public Vector4 FragmentMain(Varyings input)
    {
        var glow = Saturate(1 - Distance(input.TexCoord, uniforms.Center));
        return new Vector4(uniforms.Color * glow, 1);
    }
}
