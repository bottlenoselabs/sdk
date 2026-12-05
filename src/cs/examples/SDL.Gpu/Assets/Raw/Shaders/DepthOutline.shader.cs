// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Draws a picture with lines where the depth changes a lot: white around what's in front, and black inside of that
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include FullscreenVaryings.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class DepthOutlineShader(
    [FragmentUniforms] Vector2 depthSize,
    Texture2D colors,
    Texture2D depths) : Shader
{
    private const float LineDifference = 0.2f;

    public FullscreenVaryings VertexMain([VertexId] uint id)
    {
        return FullscreenVaryings.GetCorner(id);
    }

    public Vector4 FragmentMain(FullscreenVaryings input)
    {
        var color = colors.Sample(input.TexCoord);
        var outerLine = Step(LineDifference, GetDifference(input.TexCoord, 1));
        var innerLine = Step(LineDifference, GetDifference(input.TexCoord, 2));
        var withInnerLine = Lerp(color.XYZ, Vector3.Zero, innerLine);
        var withBothLines = Lerp(withInnerLine, Vector3.One, outerLine);
        return new Vector4(withBothLines, color.W);
    }

    // How much further away it is in the pixels around this one, at most
    private float GetDifference(Vector2 texCoord, float pixelDistance)
    {
        var offset = new Vector2(pixelDistance) / depthSize;
        var horizontalOffset = new Vector2(offset.X, 0);
        var verticalOffset = new Vector2(0, offset.Y);
        var horizontalDepth = GetFurtherDepth(texCoord, horizontalOffset);
        var verticalDepth = GetFurtherDepth(texCoord, verticalOffset);
        var depth = depths.Sample(texCoord).X;
        return Max(horizontalDepth, verticalDepth) - depth;
    }

    private float GetFurtherDepth(Vector2 texCoord, Vector2 offset)
    {
        var before = depths.Sample(texCoord - offset);
        var after = depths.Sample(texCoord + offset);
        return Max(before.X, after.X);
    }
}
