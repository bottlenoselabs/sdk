// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class GameImageTests
{
    private static readonly byte[] TwoPixels = [255, 0, 0, 255, 1, 2, 3, 255];

    [Fact]
    public void PixelsAreInRowsFromTheTop()
    {
        var image = new GameImage(1, 2, TwoPixels);
        Assert.Equal(new Rgba8U(255, 0, 0, 255), image.GetPixel(0, 0));
        Assert.Equal(new Rgba8U(1, 2, 3, 255), image.GetPixel(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => image.GetPixel(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => image.GetPixel(0, 2));
    }

    [Fact]
    public void PartsCanBeCroppedOut()
    {
        // Each pixel's red is its number, from 0 to 11
        var image = new GameImage(4, 3, [.. Enumerable.Range(0, 12).SelectMany(i => (byte[])[(byte)i, 0, 0, 255])]);
        var part = image.Crop(1, 1, 2, 2);
        Assert.Equal((2, 2), (part.Width, part.Height));
        Assert.Equal([5, 6, 9, 10], new[] { part.GetPixel(0, 0), part.GetPixel(1, 0), part.GetPixel(0, 1), part.GetPixel(1, 1) }.Select(pixel => (int)pixel.R));
        Assert.Throws<ArgumentOutOfRangeException>(() => image.Crop(3, 0, 2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => image.Crop(0, 0, 4, 4));
    }

    [Fact]
    public void DifferentPixelsAreCounted()
    {
        var image = new GameImage(2, 1, TwoPixels);
        var other = new GameImage(2, 1, [255, 0, 0, 255, 1, 2, 8, 255]);
        Assert.Equal(1, image.CountDifferentPixels(other));
        Assert.Equal(1, image.CountDifferentPixels(other, tolerance: 4));
        Assert.Equal(0, image.CountDifferentPixels(other, tolerance: 5));
        Assert.Throws<ArgumentException>(() => image.CountDifferentPixels(new GameImage(1, 2, TwoPixels)));
    }

    [Fact]
    public void PngFilesHaveThePixels()
    {
        using var stream = new MemoryStream();
        PngWriter.Write(stream, 2, 1, TwoPixels);
        var file = stream.ToArray();

        // Each chunk: the length of its data, its type, the data, and a checksum. An empty IEND is the same in every PNG
        Assert.Equal([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], file[..8]);
        Assert.Equal("IHDR", Encoding.ASCII.GetString(file, 12, 4));
        Assert.Equal([0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82], file[^12..]);

        const int dataChunk = 8 + 12 + 13;
        Assert.Equal("IDAT", Encoding.ASCII.GetString(file, dataChunk + 4, 4));
        var length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(dataChunk));
        using var data = new ZLibStream(new MemoryStream(file, dataChunk + 8, length), CompressionMode.Decompress);
        using var pixels = new MemoryStream();
        data.CopyTo(pixels);
        Assert.Equal([0, .. TwoPixels], pixels.ToArray());
    }

    [Theory]
    [InlineData(0, short.MinValue)]
    [InlineData(1, short.MaxValue)]
    [InlineData(2, short.MaxValue)]
    public void TriggersUseTheirWholeRange(float amount, short expected)
    {
        Assert.Equal(expected, GameGamepad.ToTriggerValue(amount));
    }
}
