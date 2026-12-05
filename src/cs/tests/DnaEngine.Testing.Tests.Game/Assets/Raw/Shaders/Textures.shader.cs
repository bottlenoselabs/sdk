// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Samples a texture in each of its rows, in another way. TextureTests compares them with the CPU
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

// The unused one is here to test that those after it still have the right slots
#pragma warning disable CS9113
internal sealed class TexturesShader(
    StorageTexture2D unusedPixels,
    Texture2D nearest,
    Texture2D unused,
    Texture2D linear,
    Texture2D clamped,
    StorageTexture2D pixels) : Shader
#pragma warning restore CS9113
{
    public const int RowCount = 5;

    // A triangle that covers the whole window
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
        var position = topLeft + (texCoord * (bottomRight - topLeft));

        Varyings output;
        output.TexCoord = texCoord;
        output.Position = new Vector4(position, 0, 1);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        // Also outside of the texture, on all sides
        var texCoord = (input.TexCoord * 3) - Vector2.One;
        var color = GetColor(input.TexCoord.Y * RowCount, texCoord);
        return new Vector4(color.XYZ, 1);
    }

    private static Vector4 SampleTurned(Texture2D texture, Vector2 texCoord)
    {
        return texture.Sample(new Vector2(texCoord.Y, texCoord.X));
    }

    // The size is that of TexturePixels.cs
    private static Vector4 ReadWrapped(StorageTexture2D texture, Vector2 texCoord)
    {
        var wrapped = texCoord - Floor(texCoord);
        var position = wrapped * new Vector2(3, 2);
        return texture.Read(new UInt2((uint)position.X, (uint)position.Y));
    }

    private Vector4 GetColor(float row, Vector2 texCoord)
    {
        var nearestColor = nearest.Sample(texCoord);
        var linearColor = linear.Sample(texCoord);
        var clampedColor = clamped.Sample(texCoord);
        var turnedColor = SampleTurned(linear, texCoord);
        var pixelColor = ReadWrapped(pixels, texCoord);
        if (row < 1)
        {
            return nearestColor;
        }

        if (row < 2)
        {
            return linearColor;
        }

        if (row < 3)
        {
            return clampedColor;
        }

        return row < 4 ? turnedColor : pixelColor;
    }

    internal struct Varyings
    {
        public Vector2 TexCoord;

        [Position]
        public Vector4 Position;
    }
}
