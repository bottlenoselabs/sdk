// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class TextureFileTests
{
    [Fact]
    public void ReadsWhatWasWritten()
    {
        var file = TextureFile.Read(Write(TextureFileFormat.Bc7Srgb, 8, 4, 4));

        Assert.Equal((TextureFileFormat.Bc7Srgb, 8, 4, 4), (file.Format, file.Width, file.Height, file.LevelCount));
        Assert.True(file.IsCompressed);
        // 8 by 4 pixels are 2 blocks, and the mipmaps, 4 by 2, 2 by 1 and 1 by 1, are a block each
        Assert.Equal(Enumerable.Range(0, 32).Select(value => (byte)value), file.GetLevel(0).ToArray());
        Assert.Equal(Enumerable.Range(32, 16).Select(value => (byte)value), file.GetLevel(1).ToArray());
        Assert.Equal(16, file.GetLevel(3).Length);
        Assert.Equal((1, 1), file.GetLevelSize(3));
    }

    [Fact]
    public void AFileThatEndsTooSoonIsDamaged()
    {
        var data = Write(TextureFileFormat.Rgba8, 3, 2, 2);
        for (var length = 0; length < data.Length; length++)
        {
            Assert.Throws<InvalidDataException>(() => TextureFile.Read(data[..length]));
        }
    }

    [Theory]
    // An unknown format
    [InlineData(8, 5)]
    // A width of 0
    [InlineData(12, 0)]
    // A height larger than any GPU's
    [InlineData(16, 16385)]
    // More levels than the size has
    [InlineData(20, 5)]
    // Compressed levels that are longer than the file
    [InlineData(24, 1000)]
    public void NumbersThatCannotBeRightAreDamage(int offset, int value)
    {
        var data = Write(TextureFileFormat.Bc4, 8, 4, 2);
        BitConverter.TryWriteBytes(data.AsSpan(offset, 4), value);

        var exception = Assert.Throws<InvalidDataException>(() => TextureFile.Read(data));
        Assert.Contains("damaged", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ACompressedImageIsWholeBlocks()
    {
        var data = Write(TextureFileFormat.R8, 6, 4, 1);
        BitConverter.TryWriteBytes(data.AsSpan(8, 4), (int)TextureFileFormat.Bc4);

        Assert.Throws<InvalidDataException>(() => TextureFile.Read(data));
    }

    [Fact]
    public void AnotherVersionSaysToCookAgain()
    {
        var data = Write(TextureFileFormat.R8, 1, 1, 1);
        data[4]++;

        var exception = Assert.Throws<InvalidDataException>(() => TextureFile.Read(data));
        Assert.Contains("cook it again", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LevelsAreHalfAsLargeRoundedDownToOnePixel()
    {
        Assert.Equal(5, TextureFile.GetLevelCount(16, 4));
        Assert.Equal([(16, 4), (8, 2), (4, 1), (2, 1), (1, 1)], Enumerable.Range(0, 5).Select(level => TextureFile.GetLevelSize(16, 4, level)));
        Assert.Equal(1, TextureFile.GetLevelCount(1, 1));
        Assert.Equal(15, TextureFile.GetLevelCount(16384, 3));
    }

    [Theory]
    [InlineData(TextureFileFormat.R8, 3, 2, 6)]
    [InlineData(TextureFileFormat.Rg8, 3, 2, 12)]
    [InlineData(TextureFileFormat.Rgba8Srgb, 3, 2, 24)]
    // Whole blocks at the edges
    [InlineData(TextureFileFormat.Bc4, 6, 2, 16)]
    [InlineData(TextureFileFormat.Bc5, 1, 1, 16)]
    [InlineData(TextureFileFormat.Bc7, 8, 8, 64)]
    internal void LevelLengthsAreForTheirFormat(
        TextureFileFormat format,
        int width,
        int height,
        int length)
    {
        Assert.Equal(length, TextureFile.GetLevelLength(format, width, height));
    }

    [Fact]
    public void FormatsAreTheSameAsSdls()
    {
        Assert.Equal((int)GpuTextureFormat.R8_UNORM, (int)TextureFileFormat.R8);
        Assert.Equal((int)GpuTextureFormat.R8G8_UNORM, (int)TextureFileFormat.Rg8);
        Assert.Equal((int)GpuTextureFormat.R8G8B8A8_UNORM, (int)TextureFileFormat.Rgba8);
        Assert.Equal((int)GpuTextureFormat.R8G8B8A8_UNORM_SRGB, (int)TextureFileFormat.Rgba8Srgb);
        Assert.Equal((int)GpuTextureFormat.BC4_R_UNORM, (int)TextureFileFormat.Bc4);
        Assert.Equal((int)GpuTextureFormat.BC5_RG_UNORM, (int)TextureFileFormat.Bc5);
        Assert.Equal((int)GpuTextureFormat.BC7_RGBA_UNORM, (int)TextureFileFormat.Bc7);
        Assert.Equal((int)GpuTextureFormat.BC7_RGBA_UNORM_SRGB, (int)TextureFileFormat.Bc7Srgb);
    }

    // A file whose levels are the numbers 0, 1, 2 and on
    private static byte[] Write(
        TextureFileFormat format,
        int width,
        int height,
        int levelCount)
    {
        var length = Enumerable.Range(0, levelCount)
            .Select(level => TextureFile.GetLevelSize(width, height, level))
            .Sum(size => TextureFile.GetLevelLength(format, size.Width, size.Height));
        var levels = Enumerable.Range(0, length).Select(value => (byte)value).ToArray();
        using var stream = new MemoryStream();
        new TextureFile(format, width, height, levelCount, levels).Write(stream);
        return stream.ToArray();
    }
}
