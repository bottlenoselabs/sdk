// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Text;

namespace bottlenoselabs.Assetyard;

internal static class FontTables
{
    public static ReadOnlySpan<byte> Find(ReadOnlySpan<byte> font, ReadOnlySpan<byte> tag)
    {
        return TryFind(font, tag, out var table)
            ? table
            : throw new InvalidDataException($"The font has no {Encoding.ASCII.GetString(tag)} table.");
    }

    public static bool TryFind(
        ReadOnlySpan<byte> font,
        ReadOnlySpan<byte> tag,
        out ReadOnlySpan<byte> table)
    {
        var version = font[..4];
        if (version.SequenceEqual("ttcf"u8))
        {
            throw new InvalidDataException("It's a font collection (.ttc), with several fonts in one file. Save each font as its own .ttf or .otf file.");
        }

        if (!version.SequenceEqual(new byte[] { 0, 1, 0, 0 }) && !version.SequenceEqual("OTTO"u8) && !version.SequenceEqual("true"u8))
        {
            throw new InvalidDataException("It isn't a TrueType or OpenType font.");
        }

        var tableCount = ReadUInt16(font, 4);
        for (var i = 0; i < tableCount; i++)
        {
            var record = 12 + (i * 16);
            if (font.Slice(record, 4).SequenceEqual(tag))
            {
                var offset = (int)ReadUInt32(font, record + 8);
                var length = (int)ReadUInt32(font, record + 12);
                table = font.Slice(offset, length);
                return true;
            }
        }

        table = default;
        return false;
    }

    public static int ReadUInt8(ReadOnlySpan<byte> data, int offset)
    {
        return data[offset];
    }

    public static int ReadUInt16(ReadOnlySpan<byte> data, int offset)
    {
        return BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset, 2));
    }

    public static int ReadInt16(ReadOnlySpan<byte> data, int offset)
    {
        return BinaryPrimitives.ReadInt16BigEndian(data.Slice(offset, 2));
    }

    public static uint ReadUInt32(ReadOnlySpan<byte> data, int offset)
    {
        return BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset, 4));
    }

    public static int ReadOffset32(ReadOnlySpan<byte> data, int offset)
    {
        var value = ReadUInt32(data, offset);
        return value <= int.MaxValue ? (int)value : throw new ArgumentOutOfRangeException(nameof(offset));
    }
}
