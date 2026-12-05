// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Reads the pixels of a texture without a sampler, and can mix each with the four around it
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include FullscreenVaryings.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class CustomSamplingShader(
    [FragmentUniforms] Vector2 imageSize,
    [FragmentUniforms] uint isMixed,
    StorageTexture2D image) : Shader
{
    public FullscreenVaryings VertexMain([VertexId] uint id)
    {
        return FullscreenVaryings.GetCorner(id);
    }

    public Vector4 FragmentMain(FullscreenVaryings input)
    {
        var position = input.TexCoord * imageSize;
        var color = GetPixel(position);
        if (isMixed == 0)
        {
            return color;
        }

        var oneRight = new Vector2(1, 0);
        var oneDown = new Vector2(0, 1);
        var left = GetPixel(position - oneRight);
        var right = GetPixel(position + oneRight);
        var above = GetPixel(position - oneDown);
        var below = GetPixel(position + oneDown);
        var row = left + color + right;
        var sum = above + row + below;
        return sum / 5;
    }

    // Without a sampler, nothing says what's outside of the image. Here, the pixels at its edge go on
    private Vector4 GetPixel(Vector2 position)
    {
        var lastPixel = imageSize - Vector2.One;
        var positionInside = Clamp(position, Vector2.Zero, lastPixel);
        return image.Read(new UInt2((uint)positionInside.X, (uint)positionInside.Y));
    }
}
