// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Tests;

public sealed class MipmapsTests
{
    [Fact]
    public void EachLevelIsHalfAsLargeRoundedDown()
    {
        Assert.Equal((4, 2), Mipmaps.GetNextSize(8, 4));
        Assert.Equal((2, 1), Mipmaps.GetNextSize(5, 3));
        Assert.Equal((1, 3), Mipmaps.GetNextSize(1, 7));
        Assert.Equal((1, 1), Mipmaps.GetNextSize(1, 1));
        Assert.Equal(2 * 1 * 4, Mipmaps.Halve(new byte[5 * 3 * 4], 5, 3, TextureKind.Data).Length);
    }

    [Fact]
    public void ColorsAreAveragedAsLight()
    {
        byte[] blackAndWhite = [0, 0, 0, 255, 255, 255, 255, 255, 255, 255, 255, 255, 0, 0, 0, 255];

        Assert.Equal([188, 188, 188, 255], Mipmaps.Halve(blackAndWhite, 2, 2, TextureKind.Color));
        Assert.Equal([128, 128, 128, 255], Mipmaps.Halve(blackAndWhite, 2, 2, TextureKind.Data));
        Assert.Equal([128, 128, 128, 255], Mipmaps.Halve(blackAndWhite, 2, 2, TextureKind.Gray));
    }

    [Fact]
    public void ColorsThatCantBeSeenDontCount()
    {
        byte[] cutout = [255, 0, 0, 255, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0];
        Assert.Equal([255, 0, 0, 64], Mipmaps.Halve(cutout, 2, 2, TextureKind.Color));

        byte[] invisible = [255, 0, 0, 0, 0, 0, 255, 0, 255, 0, 0, 0, 0, 0, 255, 0];
        Assert.Equal([188, 0, 188, 0], Mipmaps.Halve(invisible, 2, 2, TextureKind.Color));
    }

    [Fact]
    public void OneColorStaysTheSame()
    {
        for (var value = 0; value < 256; value++)
        {
            var color = new[] { (byte)value, (byte)(255 - value), (byte)(value / 2), (byte)value };
            var pixels = Enumerable.Repeat(color, 4).SelectMany(pixel => pixel).ToArray();
            foreach (var kind in Enum.GetValues<TextureKind>().Where(kind => kind != TextureKind.Normal))
            {
                Assert.Equal(color, Mipmaps.Halve(pixels, 2, 2, kind));
            }
        }
    }

    [Fact]
    public void OddSizesAverageThreePixelsAndPartOfTheMiddleOne()
    {
        byte[] row = [.. Gray(0), .. Gray(50), .. Gray(100), .. Gray(150), .. Gray(200)];
        byte[] expected = [.. Gray(40), .. Gray(160)];

        Assert.Equal(expected, Mipmaps.Halve(row, 5, 1, TextureKind.Data));
        Assert.Equal(expected, Mipmaps.Halve(row, 1, 5, TextureKind.Data));
        Assert.Equal(Gray(50), Mipmaps.Halve([.. Gray(0), .. Gray(50), .. Gray(100)], 3, 1, TextureKind.Data));
    }

    [Fact]
    public void NormalsAreAveragedAsDirections()
    {
        byte[] leftAndRight = [.. Normal(64, 128), .. Normal(192, 128), .. Normal(192, 128), .. Normal(64, 128)];
        Assert.Equal([128, 128, 255, 255], Mipmaps.Halve(leftAndRight, 2, 2, TextureKind.Normal));

        byte[] rightAndDown = [.. Normal(192, 128), .. Normal(128, 192), .. Normal(128, 192), .. Normal(192, 128)];
        var average = Mipmaps.Halve(rightAndDown, 2, 2, TextureKind.Normal);
        var direction = (new Vector3(average[0], average[1], average[2]) / 255f * 2) - Vector3.One;
        Assert.Equal(average[0], average[1]);
        Assert.True(average[0] > 160, $"Red is {average[0]}");
        Assert.InRange(direction.Length(), 0.99f, 1.01f);
        Assert.Equal(255, average[3]);

        byte[] flat = [.. Normal(255, 0), .. Normal(0, 255), .. Normal(0, 255), .. Normal(255, 0)];
        Assert.Equal([128, 128, 255, 255], Mipmaps.Halve(flat, 2, 2, TextureKind.Normal));
    }

    private static byte[] Gray(byte value)
    {
        return [value, value, value, value];
    }

    private static byte[] Normal(byte red, byte green)
    {
        return [red, green, 0, 255];
    }
}
