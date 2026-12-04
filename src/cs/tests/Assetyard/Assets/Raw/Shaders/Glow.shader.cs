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

    // One triangle that covers the whole window: two of its corners are outside of it
    public Varyings VertexMain([VertexId] uint id)
    {
        var texCoord = Vector2.Zero;
        if (id == 1)
        {
            texCoord.X = 2;
        }
        else if (id == 2)
        {
            texCoord.Y = 2;
        }

        var topLeft = new Vector2(-1, 1);
        var bottomRight = new Vector2(1, -1);
        var topLeftToBottomRight = bottomRight - topLeft;
        var position = topLeft + (texCoord * topLeftToBottomRight);

        Varyings output;
        output.TexCoord = texCoord;
        output.Position = new Vector4(position, 0, 1);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        var distance = Distance(input.TexCoord, uniforms.Center);
        var glow = Saturate(1 - distance);
        var color = uniforms.Color * glow;
        return new Vector4(color, 1);
    }
}
