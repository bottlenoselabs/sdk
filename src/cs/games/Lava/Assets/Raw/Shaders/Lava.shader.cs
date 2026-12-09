// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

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

    private const float Reach = 0.38f;

    private const float Brightness = 0.35f;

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
        var height = Max(uniforms.WindowSize.Y, 1);
        var aspectRatio = uniforms.WindowSize.X / height;
        var viewSize = new Vector2(aspectRatio, 1);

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

    private Vector2 GetBlobPosition(int index)
    {
        var startAngles = index * new Vector2(1.7f, 2.3f);
        var angularVelocity = new Vector2(0.21f, 0.27f) + (index * new Vector2(0.05f, 0.04f));
        var angles = (uniforms.Time * angularVelocity) + startAngles;
        return Sin(angles) * Reach;
    }

    private float GetBlobRadius(int index)
    {
        var angle = (uniforms.Time * 0.6f) + index;
        var change = RadiusChange * Sin(angle);
        return AverageRadius + change;
    }

    internal struct Varyings
    {
        public Vector2 TexCoord;

        [Position]
        public Vector4 Position;
    }

    private readonly record struct Blob(Vector2 Position, float Radius)
    {
        public float GetHeat(Vector2 pixelPosition)
        {
            var blobToPixel = pixelPosition - Position;
            var distanceSquared = Dot(blobToPixel, blobToPixel);
            var radiusSquared = Radius * Radius;

            var safeDistanceSquared = Max(distanceSquared, 0.0001f);
            return radiusSquared / safeDistanceSquared;
        }
    }
}
