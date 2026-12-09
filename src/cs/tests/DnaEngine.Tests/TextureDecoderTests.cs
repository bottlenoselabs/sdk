// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Security.Cryptography;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class TextureDecoderTests
{
    private const int BlocksPerMode = 4096;

    [Fact]
    public void Bc7IsTheSameAsAnotherDecoder()
    {
        var random = new XorShift(0x9E3779B97F4A7C15);
        var pixels = new byte[9 * BlocksPerMode * 64];
        Span<byte> block = stackalloc byte[16];
        for (var i = 0; i < 9 * BlocksPerMode; i++)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(block, random.Next());
            BinaryPrimitives.WriteUInt64LittleEndian(block[8..], random.Next());
            SetMode(block, i % 9);
            TextureDecoder.DecompressBlock(TextureFileFormat.Bc7, block, pixels.AsSpan(i * 64, 64));
        }

        Assert.Equal("E3905DA86AF355CB8C3F2F326B54C41ED10A150CA437DE87BF7BFF39BB2AF01A", Convert.ToHexString(SHA256.HashData(pixels)));
    }

    [Fact]
    public void Bc7ReservedModeIsTransparentBlack()
    {
        var block = new byte[16];
        block.AsSpan(1).Fill(0xFF);
        var pixels = new byte[64];
        pixels.AsSpan().Fill(7);

        TextureDecoder.DecompressBlock(TextureFileFormat.Bc7, block, pixels);

        Assert.All(pixels, value => Assert.Equal(0, value));
    }

    [Fact]
    public void Bc7Mode6HasItsEndpointsAndPBits()
    {
        var bits = (UInt128.One << 6) | ((UInt128)0x3FFF << 7) | ((UInt128)0x3FFF << 49) | (UInt128.One << 63) | (UInt128.One << 64);
        var block = new byte[16];
        BinaryPrimitives.WriteUInt128LittleEndian(block, bits);
        var pixels = new byte[64];

        TextureDecoder.DecompressBlock(TextureFileFormat.Bc7, block, pixels);

        Assert.Equal(Enumerable.Repeat<byte[]>([255, 1, 1, 255], 16).SelectMany(pixel => pixel), pixels);
    }

    [Fact]
    public void Bc4WithTheFirstEndpointHigherHasSixValuesBetween()
    {
        var pixels = new byte[64];

        TextureDecoder.DecompressBlock(TextureFileFormat.Bc4, CreateBc4Block(200, 100), pixels);

        byte[] values = [200, 100, 186, 171, 157, 143, 129, 114];
        Assert.Equal([.. values, .. values], Enumerable.Range(0, 16).Select(pixel => pixels[pixel * 4]));
        Assert.All(Enumerable.Range(0, 16), pixel => Assert.Equal([0, 0, 255], pixels[((pixel * 4) + 1)..((pixel * 4) + 4)]));
    }

    [Fact]
    public void Bc4WithTheFirstEndpointLowerHasFourValuesBetweenThenBlackAndWhite()
    {
        var pixels = new byte[64];

        TextureDecoder.DecompressBlock(TextureFileFormat.Bc4, CreateBc4Block(100, 200), pixels);

        byte[] values = [100, 200, 120, 140, 160, 180, 0, 255];
        Assert.Equal([.. values, .. values], Enumerable.Range(0, 16).Select(pixel => pixels[pixel * 4]));
    }

    [Fact]
    public void Bc5IsTwoBc4BlocksForRedAndGreen()
    {
        var pixels = new byte[64];

        TextureDecoder.DecompressBlock(TextureFileFormat.Bc5, [.. CreateBc4Block(200, 100), .. CreateBc4Block(100, 200)], pixels);

        Assert.Equal([200, 100, 0, 255], pixels[..4]);
        Assert.Equal([100, 200, 0, 255], pixels[4..8]);
        Assert.Equal([186, 120, 0, 255], pixels[8..12]);
    }

    [Fact]
    public void ALevelHasOnlyItsPixelsOfTheBlocksAtItsEdges()
    {
        byte[] blocks = [.. CreateBc4Block(10, 10, 0), .. CreateBc4Block(20, 20, 0), .. CreateBc4Block(30, 30, 0), .. CreateBc4Block(40, 40, 0)];
        var pixels = new byte[6 * 5];

        TextureDecoder.Decompress(TextureFileFormat.Bc4, 6, 5, blocks, pixels);

        var expected = Enumerable.Range(0, 6 * 5).Select(pixel => (byte)(10 * (1 + (pixel % 6 / 4) + (2 * (pixel / 6 / 4)))));
        Assert.Equal(expected, pixels);
    }

    [Fact]
    public void ALevelSmallerThanABlockIsItsTopLeft()
    {
        var random = new XorShift(1);
        var block = new byte[16];
        BinaryPrimitives.WriteUInt64LittleEndian(block, random.Next());
        BinaryPrimitives.WriteUInt64LittleEndian(block.AsSpan(8), random.Next());
        SetMode(block, 1);
        var blockPixels = new byte[64];
        TextureDecoder.DecompressBlock(TextureFileFormat.Bc7, block, blockPixels);
        var pixels = new byte[2 * 2 * 4];

        TextureDecoder.Decompress(TextureFileFormat.Bc7, 2, 2, block, pixels);

        Assert.Equal([.. blockPixels[..8], .. blockPixels[16..24]], pixels);
    }

    [Theory]
    [InlineData(TextureFileFormat.Bc4, TextureFileFormat.R8)]
    [InlineData(TextureFileFormat.Bc5, TextureFileFormat.Rg8)]
    [InlineData(TextureFileFormat.Bc7, TextureFileFormat.Rgba8)]
    [InlineData(TextureFileFormat.Bc7Srgb, TextureFileFormat.Rgba8Srgb)]
    [InlineData(TextureFileFormat.Rgba8, TextureFileFormat.Rgba8)]
    internal void CompressedFormatsBecomeOnesWithTheSameChannels(TextureFileFormat format, TextureFileFormat decompressedFormat)
    {
        Assert.Equal(decompressedFormat, TextureDecoder.GetDecompressedFormat(format));
    }

    private static byte[] CreateBc4Block(
        byte first,
        byte second,
        int? index = null)
    {
        var indices = 0UL;
        for (var pixel = 0; pixel < 16; pixel++)
        {
            indices |= (ulong)(index ?? (pixel % 8)) << (pixel * 3);
        }

        var block = new byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(block, (indices << 16) | ((ulong)second << 8) | first);
        return block;
    }

    private static void SetMode(Span<byte> block, int mode)
    {
        block[0] = mode == 8 ? (byte)0 : (byte)((block[0] & ~((1 << (mode + 1)) - 1)) | (1 << mode));
    }

    private struct XorShift(ulong state)
    {
        private ulong _state = state;

        public ulong Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 7;
            _state ^= _state << 17;
            return _state;
        }
    }
}
