// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace bottlenoselabs.Assetyard;

internal static class Png
{
    private const int ColorTypeGray = 0;
    private const int ColorTypeRgb = 2;
    private const int ColorTypePalette = 3;
    private const int ColorTypeGrayAlpha = 4;
    private const int ColorTypeRgba = 6;

    private const int ChunkFrameLength = 12;

    private static readonly uint[] CrcTable = CreateCrcTable();

    private static ReadOnlySpan<byte> Signature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    private static ReadOnlySpan<byte> PassStartX => [0, 4, 0, 2, 0, 1, 0];

    private static ReadOnlySpan<byte> PassStartY => [0, 0, 4, 0, 2, 0, 1];

    private static ReadOnlySpan<byte> PassStepX => [8, 8, 4, 4, 2, 2, 1];

    private static ReadOnlySpan<byte> PassStepY => [8, 8, 8, 4, 4, 2, 2];

    public static bool IsPng(ReadOnlySpan<byte> file)
    {
        return file.StartsWith(Signature);
    }

    public static (int Width, int Height, byte[] Pixels) Read(ReadOnlySpan<byte> file, int maximumSize)
    {
        if (!IsPng(file))
        {
            throw new InvalidDataException("It isn't a PNG image.");
        }

        Header? header = null;
        byte[]? palette = null;
        var transparency = ReadOnlySpan<byte>.Empty;
        using var imageData = new MemoryStream();
        var offset = Signature.Length;
        var isEnded = false;
        while (!isEnded)
        {
            if (file.Length - offset < ChunkFrameLength)
            {
                throw Damaged();
            }

            var length = BinaryPrimitives.ReadUInt32BigEndian(file[offset..]);
            if (length > (uint)(file.Length - offset - ChunkFrameLength))
            {
                throw Damaged();
            }

            var type = file.Slice(offset + 4, 4);
            var data = file.Slice(offset + 8, (int)length);
            offset += ChunkFrameLength + (int)length;
            if (header == null && !type.SequenceEqual("IHDR"u8))
            {
                throw Damaged();
            }

            if (type.SequenceEqual("IHDR"u8))
            {
                header = ReadHeader(data, maximumSize);
            }
            else if (type.SequenceEqual("PLTE"u8))
            {
                palette = ReadPalette(data);
            }
            else if (type.SequenceEqual("tRNS"u8))
            {
                transparency = data;
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                imageData.Write(data);
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                isEnded = true;
            }
            else if ((type[0] & 0x20) == 0)
            {
                throw new InvalidDataException($"It has a chunk of the type {Encoding.ASCII.GetString(type)}, which isn't in the PNG specification.");
            }
        }

        var image = header!.Value;
        if (image.ColorType == ColorTypePalette)
        {
            if (palette == null)
            {
                throw Damaged();
            }

            for (var i = 0; i < Math.Min(transparency.Length, palette.Length / 4); i++)
            {
                palette[(i * 4) + 3] = transparency[i];
            }
        }

        var filtered = Inflate(imageData, GetImageDataLength(image));
        var pixels = new byte[checked(image.Width * image.Height * 4)];
        var colorKey = ReadColorKey(image, transparency);
        if (!image.IsInterlaced)
        {
            ReadPass(image, palette, colorKey, filtered, new Pass(0, 0, 1, 1, image.Width, image.Height), pixels);
        }
        else
        {
            var passOffset = 0;
            for (var i = 0; i < PassStartX.Length; i++)
            {
                var pass = GetPass(image, i);
                if (pass.Width == 0 || pass.Height == 0)
                {
                    continue;
                }

                ReadPass(image, palette, colorKey, filtered.AsSpan(passOffset), pass, pixels);
                passOffset += pass.Height * (1 + GetRowLength(image, pass.Width));
            }
        }

        return (image.Width, image.Height, pixels);
    }

    public static void Write(
        Stream stream,
        int width,
        int height,
        ReadOnlySpan<byte> pixels)
    {
        var rowLength = checked(width * 4);
        ArgumentOutOfRangeException.ThrowIfNotEqual(pixels.Length, checked(rowLength * height));
        stream.Write(Signature);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 8;
        header[9] = ColorTypeRgba;
        header[10..].Clear();
        WriteChunk(stream, "IHDR"u8, header);
        using var imageData = new MemoryStream();
        using (var zlib = new ZLibStream(imageData, CompressionLevel.NoCompression, leaveOpen: true))
        {
            for (var y = 0; y < height; y++)
            {
                zlib.WriteByte(0);
                zlib.Write(pixels.Slice(y * rowLength, rowLength));
            }
        }

        WriteChunk(stream, "IDAT"u8, imageData.GetBuffer().AsSpan(0, (int)imageData.Length));
        WriteChunk(stream, "IEND"u8, []);
    }

    private static Header ReadHeader(ReadOnlySpan<byte> data, int maximumSize)
    {
        if (data.Length != 13)
        {
            throw Damaged();
        }

        var width = BinaryPrimitives.ReadUInt32BigEndian(data);
        var height = BinaryPrimitives.ReadUInt32BigEndian(data[4..]);
        int bitDepth = data[8];
        int colorType = data[9];
        var isValidDepth = colorType switch
        {
            ColorTypeGray => bitDepth is 1 or 2 or 4 or 8 or 16,
            ColorTypePalette => bitDepth is 1 or 2 or 4 or 8,
            ColorTypeRgb or ColorTypeGrayAlpha or ColorTypeRgba => bitDepth is 8 or 16,
            _ => false
        };
        if (width == 0 || height == 0 || !isValidDepth || data[10] != 0 || data[11] != 0 || data[12] > 1)
        {
            throw Damaged();
        }

        if (width > maximumSize || height > maximumSize)
        {
            throw new InvalidDataException($"It's {width} by {height} pixels; the most is {maximumSize} by {maximumSize}.");
        }

        return new Header((int)width, (int)height, bitDepth, colorType, data[12] == 1);
    }

    private static byte[] ReadPalette(ReadOnlySpan<byte> data)
    {
        if (data.Length % 3 != 0 || data.Length == 0 || data.Length > 256 * 3)
        {
            throw Damaged();
        }

        var palette = new byte[data.Length / 3 * 4];
        for (var i = 0; i < data.Length / 3; i++)
        {
            data.Slice(i * 3, 3).CopyTo(palette.AsSpan(i * 4));
            palette[(i * 4) + 3] = 255;
        }

        return palette;
    }

    private static ushort[]? ReadColorKey(Header image, ReadOnlySpan<byte> transparency)
    {
        var channelCount = image.ColorType switch
        {
            ColorTypeGray => 1,
            ColorTypeRgb => 3,
            _ => 0
        };
        if (channelCount == 0 || transparency.Length < channelCount * 2)
        {
            return null;
        }

        var key = new ushort[channelCount];
        for (var i = 0; i < channelCount; i++)
        {
            key[i] = BinaryPrimitives.ReadUInt16BigEndian(transparency[(i * 2)..]);
        }

        return key;
    }

    private static byte[] Inflate(MemoryStream imageData, int length)
    {
        var filtered = new byte[length];
        imageData.Position = 0;
        try
        {
            using var zlib = new ZLibStream(imageData, CompressionMode.Decompress, leaveOpen: true);
            zlib.ReadExactly(filtered);
        }
        catch (Exception exception) when (exception is InvalidDataException or EndOfStreamException)
        {
            throw new InvalidDataException("The PNG image is damaged: its pixels can't be read.", exception);
        }

        return filtered;
    }

    private static void ReadPass(
        Header image,
        byte[]? palette,
        ushort[]? colorKey,
        Span<byte> filtered,
        Pass pass,
        Span<byte> pixels)
    {
        var rowLength = GetRowLength(image, pass.Width);
        var pixelStep = Math.Max(1, GetChannelCount(image.ColorType) * image.BitDepth / 8);
        var previousRow = Span<byte>.Empty;
        for (var y = 0; y < pass.Height; y++)
        {
            var start = y * (1 + rowLength);
            var filter = filtered[start];
            var row = filtered.Slice(start + 1, rowLength);
            Unfilter(filter, row, previousRow, pixelStep);
            var destinationY = pass.StartY + (y * pass.StepY);
            for (var x = 0; x < pass.Width; x++)
            {
                var destinationX = pass.StartX + (x * pass.StepX);
                var pixel = pixels.Slice(((destinationY * image.Width) + destinationX) * 4, 4);
                ReadPixel(image, palette, colorKey, row, x, pixel);
            }

            previousRow = row;
        }
    }

    private static void Unfilter(
        byte filter,
        Span<byte> row,
        ReadOnlySpan<byte> previousRow,
        int pixelStep)
    {
        for (var i = 0; i < row.Length; i++)
        {
            var left = i >= pixelStep ? row[i - pixelStep] : 0;
            var above = previousRow.IsEmpty ? 0 : previousRow[i];
            var aboveLeft = !previousRow.IsEmpty && i >= pixelStep ? previousRow[i - pixelStep] : 0;
            var prediction = filter switch
            {
                0 => 0,
                1 => left,
                2 => above,
                3 => (left + above) / 2,
                4 => PaethPredictor(left, above, aboveLeft),
                _ => throw Damaged()
            };
            row[i] = (byte)(row[i] + prediction);
        }
    }

    private static int PaethPredictor(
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

    private static void ReadPixel(
        Header image,
        byte[]? palette,
        ushort[]? colorKey,
        ReadOnlySpan<byte> row,
        int x,
        Span<byte> pixel)
    {
        switch (image.ColorType)
        {
            case ColorTypeGray:
                {
                    var gray = ReadSample(image, row, x, 0);
                    pixel[..3].Fill(ToByte(image, gray));
                    pixel[3] = colorKey != null && gray == colorKey[0] ? (byte)0 : (byte)255;
                    break;
                }

            case ColorTypeRgb:
                {
                    var red = ReadSample(image, row, x, 0);
                    var green = ReadSample(image, row, x, 1);
                    var blue = ReadSample(image, row, x, 2);
                    pixel[0] = ToByte(image, red);
                    pixel[1] = ToByte(image, green);
                    pixel[2] = ToByte(image, blue);
                    var isTransparent = colorKey != null && red == colorKey[0] && green == colorKey[1] && blue == colorKey[2];
                    pixel[3] = isTransparent ? (byte)0 : (byte)255;
                    break;
                }

            case ColorTypePalette:
                {
                    var index = ReadSample(image, row, x, 0) * 4;
                    if (index >= palette!.Length)
                    {
                        throw new InvalidDataException("The PNG image is damaged: a pixel has a color that its palette doesn't have.");
                    }

                    palette.AsSpan(index, 4).CopyTo(pixel);
                    break;
                }

            case ColorTypeGrayAlpha:
                pixel[..3].Fill(ToByte(image, ReadSample(image, row, x, 0)));
                pixel[3] = ToByte(image, ReadSample(image, row, x, 1));
                break;

            default:
                for (var channel = 0; channel < 4; channel++)
                {
                    pixel[channel] = ToByte(image, ReadSample(image, row, x, channel));
                }

                break;
        }
    }

    private static int ReadSample(
        Header image,
        ReadOnlySpan<byte> row,
        int x,
        int channel)
    {
        var channelCount = GetChannelCount(image.ColorType);
        switch (image.BitDepth)
        {
            case 16:
                return BinaryPrimitives.ReadUInt16BigEndian(row[(((x * channelCount) + channel) * 2)..]);
            case 8:
                return row[(x * channelCount) + channel];
            default:
                var bitOffset = x * image.BitDepth;
                var shift = 8 - image.BitDepth - (bitOffset % 8);
                return (row[bitOffset / 8] >> shift) & ((1 << image.BitDepth) - 1);
        }
    }

    private static byte ToByte(Header image, int sample)
    {
        return image.BitDepth switch
        {
            16 => (byte)(((sample * 255) + 32767) / 65535),
            8 => (byte)sample,
            _ => (byte)(sample * 255 / ((1 << image.BitDepth) - 1))
        };
    }

    private static int GetChannelCount(int colorType)
    {
        return colorType switch
        {
            ColorTypeRgb => 3,
            ColorTypeGrayAlpha => 2,
            ColorTypeRgba => 4,
            _ => 1
        };
    }

    private static int GetRowLength(Header image, int width)
    {
        return checked((width * GetChannelCount(image.ColorType) * image.BitDepth) + 7) / 8;
    }

    private static int GetImageDataLength(Header image)
    {
        if (!image.IsInterlaced)
        {
            return checked(image.Height * (1 + GetRowLength(image, image.Width)));
        }

        var length = 0;
        for (var i = 0; i < PassStartX.Length; i++)
        {
            var pass = GetPass(image, i);
            if (pass.Width > 0 && pass.Height > 0)
            {
                length = checked(length + (pass.Height * (1 + GetRowLength(image, pass.Width))));
            }
        }

        return length;
    }

    private static Pass GetPass(Header image, int index)
    {
        int startX = PassStartX[index];
        int startY = PassStartY[index];
        int stepX = PassStepX[index];
        int stepY = PassStepY[index];
        var width = image.Width > startX ? (image.Width - startX + stepX - 1) / stepX : 0;
        var height = image.Height > startY ? (image.Height - startY + stepY - 1) / stepY : 0;
        return new Pass(startX, startY, stepX, stepY, width, height);
    }

    private static void WriteChunk(
        Stream stream,
        ReadOnlySpan<byte> type,
        ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        stream.Write(number);
        stream.Write(type);
        stream.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(number, ComputeCrc(type, data));
        stream.Write(number);
    }

    private static uint ComputeCrc(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in type)
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        foreach (var value in data)
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFFu;
    }

    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];
        for (var value = 0u; value < table.Length; value++)
        {
            var crc = value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }

            table[value] = crc;
        }

        return table;
    }

    private static InvalidDataException Damaged()
    {
        return new InvalidDataException("The PNG image is damaged.");
    }

    private readonly record struct Header(
        int Width,
        int Height,
        int BitDepth,
        int ColorType,
        bool IsInterlaced);

    private readonly record struct Pass(
        int StartX,
        int StartY,
        int StepX,
        int StepY,
        int Width,
        int Height);
}
