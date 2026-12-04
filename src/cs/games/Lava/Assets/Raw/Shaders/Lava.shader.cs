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
    private const float AverageRadius = 0.07f;
    private const float RadiusChange = 0.025f;

    // How far blobs go from the center, where 0.5 is the edge of the window
    private const float Reach = 0.38f;

    // Higher makes the blobs larger and brighter
    private const float Brightness = 0.35f;

    // One triangle that covers the whole window: two of its corners are outside of it, twice as far as the window's own corners.
    // Texture coordinates go from (0, 0) at the window's top left to (1, 1) at its bottom right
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

        // On the GPU, the window goes from (-1, 1) at its top left to (1, -1) at its bottom right
        var topLeft = new Vector2(-1, 1);
        var bottomRight = new Vector2(1, -1);
        var topLeftToBottomRight = bottomRight - topLeft;
        var position = topLeft + (texCoord * topLeftToBottomRight);

        Varyings output;
        output.TexCoord = texCoord;
        output.Position = new Vector4(position, 0, 1);
        return output;
    }

    // Each blob of lava gives heat to what's around it, and the total heat of a pixel picks its color
    public Vector4 FragmentMain(Varyings input)
    {
        // Wider than high for most windows, so that blobs are round
        var height = Max(uniforms.WindowSize.Y, 1);
        var aspectRatio = uniforms.WindowSize.X / height;
        var viewSize = new Vector2(aspectRatio, 1);

        // The origin of positions is the center of the window
        var windowCenter = new Vector2(0.5f);
        var pixelPosition = (input.TexCoord - windowCenter) * viewSize;

        var heat = 0f;
        for (var i = 0; i < BlobCount; i++)
        {
            var blobPosition = GetBlobPosition(i) * viewSize;
            var blob = new Blob(blobPosition, GetBlobRadius(i));
            heat += blob.GetHeat(pixelPosition);
        }

        var brightness = Saturate(heat * Brightness);
        var color = Palette.GetColor(brightness);
        return new Vector4(color, 1);
    }

    // Blobs swing from side to side, and up and down, each at its own speed
    private Vector2 GetBlobPosition(int index)
    {
        // Two angles in radians, one for x and one for y, and how fast each of them changes in a second
        var startAngles = index * new Vector2(1.7f, 2.3f);
        var angularVelocity = new Vector2(0.21f, 0.27f) + (index * new Vector2(0.05f, 0.04f));
        var angles = (uniforms.Time * angularVelocity) + startAngles;
        return Sin(angles) * Reach;
    }

    // Blobs grow and shrink slowly, not all at the same time
    private float GetBlobRadius(int index)
    {
        var angle = (uniforms.Time * 0.6f) + index;
        var change = RadiusChange * Sin(angle);
        return AverageRadius + change;
    }

    // From the vertex shader to the fragment shader
    internal struct Varyings
    {
        public Vector2 TexCoord;

        [Position]
        public Vector4 Position;
    }

    private readonly record struct Blob(Vector2 Position, float Radius)
    {
        // 1 at the blob's edge, more inside, and less further away
        public float GetHeat(Vector2 pixelPosition)
        {
            var blobToPixel = pixelPosition - Position;
            var distanceSquared = Dot(blobToPixel, blobToPixel);
            var radiusSquared = Radius * Radius;

            // Not 0, in the middle of the blob
            var safeDistanceSquared = Max(distanceSquared, 0.0001f);
            return radiusSquared / safeDistanceSquared;
        }
    }
}
