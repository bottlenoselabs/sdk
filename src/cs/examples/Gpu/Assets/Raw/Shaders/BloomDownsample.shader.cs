// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Draws a texture to one of half its size. Each pixel is the average of those around it, so small bright ones don't flicker. The method is
// from Call of Duty: Advanced Warfare, presented at SIGGRAPH 2014
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include FullscreenVaryings.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class BloomDownsampleShader([FragmentUniforms] Vector2 sourceSize, Texture2D source) : Shader
{
    // One triangle that covers the whole texture: two of its corners are outside of it. The other Bloom shaders use this too
    public FullscreenVaryings VertexMain([VertexId] uint id)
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
        var position = topLeft + (texCoord * (bottomRight - topLeft));

        FullscreenVaryings output;
        output.TexCoord = texCoord;
        output.Position = new Vector4(position, 0, 1);
        return output;
    }

    public Vector4 FragmentMain(FullscreenVaryings input)
    {
        var center = input.TexCoord;
        var pixelSize = Vector2.One / sourceSize;

        // In pixels of the source, with how much each of them counts. All together, that's 1
        var color = source.Sample(center).XYZ * 0.125f;
        color += SampleCorners(center, pixelSize) * 0.5f;
        color += SampleSides(center, pixelSize * 2) * 0.25f;
        color += SampleCorners(center, pixelSize * 2) * 0.125f;
        return new Vector4(color, 1);
    }

    // The average of the four positions that are this far away, diagonally
    private Vector3 SampleCorners(Vector2 center, Vector2 distance)
    {
        var otherDiagonal = new Vector2(distance.X, -distance.Y);
        var sum = SampleBothSides(center, distance) + SampleBothSides(center, otherDiagonal);
        return sum / 4;
    }

    // The average of the four positions that are this far to the left, right, top and bottom
    private Vector3 SampleSides(Vector2 center, Vector2 distance)
    {
        var right = new Vector2(distance.X, 0);
        var down = new Vector2(0, distance.Y);
        var sum = SampleBothSides(center, right) + SampleBothSides(center, down);
        return sum / 4;
    }

    private Vector3 SampleBothSides(Vector2 center, Vector2 offset)
    {
        var before = source.Sample(center - offset);
        var after = source.Sample(center + offset);
        return before.XYZ + after.XYZ;
    }
}
