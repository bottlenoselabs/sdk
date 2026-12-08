// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace bottlenoselabs.Assetyard.Tests;

/// <summary>
///     Reading PNG images in every format of the specification, and writing them for bc7enc. The images are made here, in each format,
///     interlaced or not, with each filter, so what they hold is known.
/// </summary>
public sealed class PngTests
{
    private const int Gray = 0;
    private const int Rgb = 2;
    private const int Palette = 3;
    private const int GrayAlpha = 4;
    private const int Rgba = 6;

    // Odd, and not a multiple of 8: the last byte of a row of small pixels is partly empty, and interlaced passes have fewer pixels
    private const int Width = 7;
    private const int Height = 6;

    [Theory]
    [InlineData(Gray, 1)]
    [InlineData(Gray, 2)]
    [InlineData(Gray, 4)]
    [InlineData(Gray, 8)]
    [InlineData(Gray, 16)]
    [InlineData(Rgb, 8)]
    [InlineData(Rgb, 16)]
    [InlineData(Palette, 1)]
    [InlineData(Palette, 2)]
    [InlineData(Palette, 4)]
    [InlineData(Palette, 8)]
    [InlineData(GrayAlpha, 8)]
    [InlineData(GrayAlpha, 16)]
    [InlineData(Rgba, 8)]
    [InlineData(Rgba, 16)]
    public void ReadsEveryFormat(int colorType, int bitDepth)
    {
        var random = new TestRandom((ulong)((colorType * 100) + bitDepth));
        var image = TestImage.Create(random, colorType, bitDepth);
        var expected = image.ToRgba();
        bool[] interlacing = [false, true];
        foreach (var isInterlaced in interlacing)
        {
            // Each row with the next filter, starting with each: the first row, with nothing above it, too
            for (var firstFilter = 0; firstFilter < 5; firstFilter++)
            {
                var file = image.Encode(isInterlaced, firstFilter);

                var (width, height, pixels) = Png.Read(file, 16384);

                Assert.Equal((Width, Height), (width, height));
                Assert.True(
                    expected.AsSpan().SequenceEqual(pixels),
                    $"Interlaced: {isInterlaced}, first filter: {firstFilter}. Expected {Convert.ToHexString(expected)}, read {Convert.ToHexString(pixels)}");
            }
        }
    }

    [Fact]
    public void ColorKeyMakesOneColorTransparent()
    {
        // The first pixel has the key's color, and the second almost: in the image's own bit depth, so in 16 bits 0x1234 is transparent
        // and 0x1235 isn't, though they're the same in 8 bits
        (int ColorType, int BitDepth, ushort[] Key, ushort[] Opaque)[] cases =
        [
            (Gray, 4, [5], [6]),
            (Gray, 8, [77], [78]),
            (Gray, 16, [0x1234], [0x1235]),
            (Rgb, 8, [10, 20, 30], [10, 20, 31]),
            (Rgb, 16, [0x1000, 0x2000, 0x3000], [0x1000, 0x2000, 0x3001])
        ];
        foreach (var (colorType, bitDepth, key, opaque) in cases)
        {
            var image = new TestImage(colorType, bitDepth, 2, 1, [.. key, .. opaque]);
            // Each channel of the key in 2 bytes, whatever the bit depth
            var transparency = new byte[key.Length * 2];
            for (var i = 0; i < key.Length; i++)
            {
                BinaryPrimitives.WriteUInt16BigEndian(transparency.AsSpan(i * 2), key[i]);
            }

            var (_, _, pixels) = Png.Read(image.Encode(transparency: transparency), 16384);

            Assert.True(pixels[3] == 0 && pixels[7] == 255, $"Color type {colorType}, {bitDepth} bits: alpha {pixels[3]} and {pixels[7]}");
            // The color is still there, for mipmaps that average the colors of pixels that can't be seen
            Assert.Equal(image.ToRgba().AsSpan(0, 3).ToArray(), pixels.AsSpan(0, 3).ToArray());
        }
    }

    [Fact]
    public void ReadsWhatItWrites()
    {
        var pixels = new byte[5 * 3 * 4];
        new TestRandom(1).NextBytes(pixels);
        using var stream = new MemoryStream();

        Png.Write(stream, 5, 3, pixels);

        var file = stream.ToArray();
        Assert.True(Png.IsPng(file));
        var (width, height, readPixels) = Png.Read(file, 16384);
        Assert.Equal((5, 3), (width, height));
        Assert.Equal(pixels, readPixels);
        // Its chunks have the right CRCs: bc7enc checks them
        var chunkTypes = new List<string>();
        for (var offset = 8; offset < file.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(offset));
            var typeAndData = file.AsSpan(offset + 4, 4 + length);
            Assert.Equal(TestImage.ComputeCrc(typeAndData), BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(offset + 8 + length)));
            chunkTypes.Add(Encoding.ASCII.GetString(typeAndData[..4]));
            offset += 12 + length;
        }

        string[] expectedChunkTypes = ["IHDR", "IDAT", "IEND"];
        Assert.Equal(expectedChunkTypes, chunkTypes);
        // Pixels that aren't the width and height
        Assert.Throws<ArgumentOutOfRangeException>(() => Png.Write(Stream.Null, 5, 3, pixels.AsSpan(4)));
    }

    [Fact]
    public void CrcIsPngs()
    {
        // The CRC of every PNG image's last chunk, IEND, which has no data
        Assert.Equal(0xAE426082u, TestImage.ComputeCrc("IEND"u8));
    }

    [Fact]
    public void IgnoresChunksThatArentNeededToShowTheImage()
    {
        var image = TestImage.Create(new TestRandom(2), Rgba, 8);

        var (_, _, pixels) = Png.Read(image.Encode(extraChunk: ("tEXt", "Comment\0Hi"u8.ToArray())), 16384);

        Assert.Equal(image.ToRgba(), pixels);
    }

    [Fact]
    public void RefusesWhatItCantRead()
    {
        var image = TestImage.Create(new TestRandom(3), Rgba, 8);
        var file = image.Encode();

        AssertRefused("It isn't a PNG image.", "not a PNG image"u8.ToArray());
        // It ends before its last chunk, or in the middle of one
        AssertRefused("The PNG image is damaged.", file.AsSpan(0, 8).ToArray());
        AssertRefused("The PNG image is damaged.", file.AsSpan(0, file.Length - 12).ToArray());
        AssertRefused("The PNG image is damaged.", file.AsSpan(0, 20).ToArray());
        // A chunk that says it's longer than the file
        var tooLong = file.ToArray();
        BinaryPrimitives.WriteInt32BigEndian(tooLong.AsSpan(8), 1000);
        AssertRefused("The PNG image is damaged.", tooLong);
        // Another chunk before the header
        AssertRefused("The PNG image is damaged.", Splice(file, 8, Chunk("tEXt", "A\0B"u8.ToArray())));
        // A chunk that's needed to show the image, which the specification doesn't have
        AssertRefused("It has a chunk of the type ABCD, which isn't in the PNG specification.", image.Encode(extraChunk: ("ABCD", [1])));
        // A palette image without its palette, or with a pixel whose color it doesn't have
        var paletteImage = new TestImage(Palette, 8, 2, 1, [0, 1]);
        AssertRefused("The PNG image is damaged.", paletteImage.Encode(palette: []));
        AssertRefused("The PNG image is damaged: a pixel has a color that its palette doesn't have.", paletteImage.Encode(palette: [1, 2, 3]));
        AssertRefused("The PNG image is damaged.", paletteImage.Encode(palette: [1, 2, 3, 4]));
        // Pixels that end too soon, or aren't compressed with zlib
        AssertRefused("The PNG image is damaged: its pixels can't be read.", image.Encode(imageData: data => data.AsSpan(0, data.Length / 2).ToArray()));
        AssertRefused("The PNG image is damaged: its pixels can't be read.", image.Encode(imageData: _ => [1, 2, 3, 4, 5, 6]));
        // A filter that isn't one of the five
        AssertRefused("The PNG image is damaged.", image.Encode(firstFilter: 5));
        // A header that isn't 13 bytes, a bit depth that the color type can't have, and methods that the specification doesn't have
        AssertRefused("The PNG image is damaged.", image.Encode(header: header => header[..12]));
        AssertRefused("The PNG image is damaged.", image.Encode(header: header => With(header, 8, 4)));
        AssertRefused("The PNG image is damaged.", new TestImage(Palette, 16, 1, 1, [0]).Encode(palette: [1, 2, 3]));
        AssertRefused("The PNG image is damaged.", image.Encode(header: header => With(header, 3, 0)));
        AssertRefused("The PNG image is damaged.", image.Encode(header: header => With(header, 10, 1)));
        AssertRefused("The PNG image is damaged.", image.Encode(header: header => With(header, 11, 1)));
        AssertRefused("The PNG image is damaged.", image.Encode(header: header => With(header, 12, 2)));
        // Larger than the most a texture can be
        Assert.Equal("It's 7 by 6 pixels; the most is 4 by 4.", Assert.Throws<InvalidDataException>(() => Png.Read(file, 4)).Message);
    }

    private static void AssertRefused(string message, byte[] file)
    {
        Assert.Equal(message, Assert.Throws<InvalidDataException>(() => Png.Read(file, 16384)).Message);
    }

    private static byte[] With(
        byte[] bytes,
        int index,
        byte value)
    {
        var changed = bytes.ToArray();
        changed[index] = value;
        return changed;
    }

    private static byte[] Splice(
        byte[] file,
        int offset,
        byte[] inserted)
    {
        return [.. file.AsSpan(0, offset), .. inserted, .. file.AsSpan(offset)];
    }

    private static byte[] Chunk(string type, byte[] data)
    {
        var chunk = new byte[12 + data.Length];
        BinaryPrimitives.WriteInt32BigEndian(chunk, data.Length);
        Encoding.ASCII.GetBytes(type).CopyTo(chunk, 4);
        data.CopyTo(chunk, 8);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8 + data.Length), TestImage.ComputeCrc(chunk.AsSpan(4, 4 + data.Length)));
        return chunk;
    }

    /// <summary>
    ///     An image in one of PNG's formats: its samples are the values in the file, in its bit depth, each pixel's channels together;
    ///     a palette image's are indices.
    /// </summary>
    private sealed record TestImage(
        int ColorType,
        int BitDepth,
        int Width,
        int Height,
        ushort[] Samples)
    {
        // Each color of a palette image's palette: red, green and blue, from the seed of its first test
        private static readonly byte[] PaletteColors = CreatePalette();

        private int ChannelCount => ColorType switch
        {
            Rgb => 3,
            GrayAlpha => 2,
            Rgba => 4,
            _ => 1
        };

        // Alpha for the first half of a palette's colors, from a tRNS chunk: the others are opaque
        private int TransparencyLength => (1 << Math.Min(BitDepth, 8)) / 2;

        public static TestImage Create(
            TestRandom random,
            int colorType,
            int bitDepth)
        {
            var image = new TestImage(colorType, bitDepth, PngTests.Width, PngTests.Height, []);
            var maximum = (1 << bitDepth) - 1;
            var samples = new ushort[image.Width * image.Height * image.ChannelCount];
            for (var i = 0; i < samples.Length; i++)
            {
                samples[i] = (ushort)random.Next(maximum + 1);
            }

            return image with { Samples = samples };
        }

        /// <summary>
        ///     The CRC-32 of PNG and zlib, computed bit by bit.
        /// </summary>
        public static uint ComputeCrc(ReadOnlySpan<byte> bytes)
        {
            var crc = 0xFFFFFFFFu;
            foreach (var value in bytes)
            {
                crc ^= value;
                for (var bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
                }
            }

            return ~crc;
        }

        /// <summary>
        ///     What the image is as 8-bit red, green, blue and alpha.
        /// </summary>
        public byte[] ToRgba()
        {
            var pixels = new byte[Width * Height * 4];
            for (var i = 0; i < Width * Height; i++)
            {
                var samples = Samples.AsSpan(i * ChannelCount, ChannelCount);
                var pixel = pixels.AsSpan(i * 4, 4);
                switch (ColorType)
                {
                    case Gray:
                        pixel[..3].Fill(ToByte(samples[0]));
                        pixel[3] = 255;
                        break;
                    case Rgb:
                        pixel[0] = ToByte(samples[0]);
                        pixel[1] = ToByte(samples[1]);
                        pixel[2] = ToByte(samples[2]);
                        pixel[3] = 255;
                        break;
                    case Palette:
                        PaletteColors.AsSpan(samples[0] * 3, 3).CopyTo(pixel);
                        pixel[3] = samples[0] < TransparencyLength ? GetPaletteAlpha(samples[0]) : (byte)255;
                        break;
                    case GrayAlpha:
                        pixel[..3].Fill(ToByte(samples[0]));
                        pixel[3] = ToByte(samples[1]);
                        break;
                    default:
                        for (var channel = 0; channel < 4; channel++)
                        {
                            pixel[channel] = ToByte(samples[channel]);
                        }

                        break;
                }
            }

            return pixels;
        }

        /// <summary>
        ///     Writes the image as a PNG file, with its pixels in two IDAT chunks. A palette image has a palette with a color for each
        ///     index, and a tRNS chunk for half of them.
        /// </summary>
        /// <param name="isInterlaced">Whether its pixels are in the 7 passes of Adam7.</param>
        /// <param name="firstFilter">The filter of the first row: each row after it has the next, and 4 is followed by 0.</param>
        /// <param name="palette">Another palette, or none when it's empty.</param>
        /// <param name="transparency">A tRNS chunk.</param>
        /// <param name="extraChunk">A chunk to write before the pixels.</param>
        /// <param name="header">Changes the IHDR chunk.</param>
        /// <param name="imageData">Changes the pixels, compressed with zlib.</param>
        public byte[] Encode(
            bool isInterlaced = false,
            int firstFilter = 0,
            byte[]? palette = null,
            byte[]? transparency = null,
            (string Type, byte[] Data)? extraChunk = null,
            Func<byte[], byte[]>? header = null,
            Func<byte[], byte[]>? imageData = null)
        {
            var headerData = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(headerData, Width);
            BinaryPrimitives.WriteInt32BigEndian(headerData.AsSpan(4), Height);
            headerData[8] = (byte)BitDepth;
            headerData[9] = (byte)ColorType;
            headerData[12] = isInterlaced ? (byte)1 : (byte)0;
            using var file = new MemoryStream();
            file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
            file.Write(Chunk("IHDR", header?.Invoke(headerData) ?? headerData));
            if (ColorType == Palette)
            {
                palette ??= PaletteColors.AsSpan(0, (1 << BitDepth) * 3).ToArray();
                if (palette.Length > 0)
                {
                    file.Write(Chunk("PLTE", palette));
                }

                transparency ??= [.. Enumerable.Range(0, TransparencyLength).Select(GetPaletteAlpha)];
            }

            if (transparency != null)
            {
                file.Write(Chunk("tRNS", transparency));
            }

            if (extraChunk is { } chunk)
            {
                file.Write(Chunk(chunk.Type, chunk.Data));
            }

            var compressed = Compress(Filter(isInterlaced, firstFilter));
            compressed = imageData?.Invoke(compressed) ?? compressed;
            file.Write(Chunk("IDAT", compressed[..(compressed.Length / 2)]));
            file.Write(Chunk("IDAT", compressed[(compressed.Length / 2)..]));
            file.Write(Chunk("IEND", []));
            return file.ToArray();
        }

        private static byte[] CreatePalette()
        {
            var colors = new byte[256 * 3];
            new TestRandom(4).NextBytes(colors);
            return colors;
        }

        // Opacity that isn't 0 or 255, and differs for each color
        private static byte GetPaletteAlpha(int index)
        {
            return (byte)(index + 1);
        }

        private static byte[] Compress(byte[] data)
        {
            using var compressed = new MemoryStream();
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal))
            {
                zlib.Write(data);
            }

            return compressed.ToArray();
        }

        // Each row's bytes as the difference to a prediction from its neighbors, with its filter before them. An interlaced image is 7 smaller
        // images, each of every eighth, fourth or second pixel across and down, without the ones that are empty; their first rows have
        // nothing above them
        private byte[] Filter(bool isInterlaced, int firstFilter)
        {
            int[][] passes = isInterlaced
                ? [[0, 0, 8, 8], [4, 0, 8, 8], [0, 4, 4, 8], [2, 0, 4, 4], [0, 2, 2, 4], [1, 0, 2, 2], [0, 1, 1, 2]]
                : [[0, 0, 1, 1]];
            var bytesPerPixel = Math.Max(1, ChannelCount * BitDepth / 8);
            using var filtered = new MemoryStream();
            var rowIndex = 0;
            foreach (var pass in passes)
            {
                var columns = Enumerable.Range(0, Width).Where(x => x >= pass[0] && (x - pass[0]) % pass[2] == 0).ToArray();
                var rows = Enumerable.Range(0, Height).Where(y => y >= pass[1] && (y - pass[1]) % pass[3] == 0).ToArray();
                if (columns.Length == 0 || rows.Length == 0)
                {
                    continue;
                }

                var previous = new byte[((columns.Length * ChannelCount * BitDepth) + 7) / 8];
                foreach (var y in rows)
                {
                    var row = PackRow(columns, y);
                    var filter = firstFilter >= 5 ? firstFilter : (firstFilter + rowIndex) % 5;
                    filtered.WriteByte((byte)filter);
                    for (var i = 0; i < row.Length; i++)
                    {
                        int left = i >= bytesPerPixel ? row[i - bytesPerPixel] : 0;
                        int above = previous[i];
                        int aboveLeft = i >= bytesPerPixel ? previous[i - bytesPerPixel] : 0;
                        var prediction = filter switch
                        {
                            1 => left,
                            2 => above,
                            3 => (left + above) / 2,
                            4 => Paeth(left, above, aboveLeft),
                            _ => 0
                        };
                        filtered.WriteByte((byte)(row[i] - prediction));
                    }

                    previous = row;
                    rowIndex++;
                }
            }

            return filtered.ToArray();
        }

        // The samples of some of a row's pixels, packed: 16-bit ones big-endian, and smaller ones from the high bits of each byte
        private byte[] PackRow(int[] columns, int y)
        {
            var row = new byte[((columns.Length * ChannelCount * BitDepth) + 7) / 8];
            var bitOffset = 0;
            foreach (var x in columns)
            {
                foreach (var sample in Samples.AsSpan(((y * Width) + x) * ChannelCount, ChannelCount))
                {
                    if (BitDepth == 16)
                    {
                        BinaryPrimitives.WriteUInt16BigEndian(row.AsSpan(bitOffset / 8), sample);
                    }
                    else
                    {
                        row[bitOffset / 8] |= (byte)(sample << (8 - BitDepth - (bitOffset % 8)));
                    }

                    bitOffset += BitDepth;
                }
            }

            return row;
        }

        private static int Paeth(
            int left,
            int above,
            int aboveLeft)
        {
            var estimate = left + above - aboveLeft;
            var leftDistance = Math.Abs(estimate - left);
            var aboveDistance = Math.Abs(estimate - above);
            var aboveLeftDistance = Math.Abs(estimate - aboveLeft);
            if (leftDistance <= aboveDistance && leftDistance <= aboveLeftDistance)
            {
                return left;
            }

            return aboveDistance <= aboveLeftDistance ? above : aboveLeft;
        }

        // A sample as a byte: scaled from its bit depth, to the nearest
        private byte ToByte(ushort sample)
        {
            var maximum = (1 << BitDepth) - 1;
            return (byte)Math.Round(sample * 255.0 / maximum);
        }
    }
}
