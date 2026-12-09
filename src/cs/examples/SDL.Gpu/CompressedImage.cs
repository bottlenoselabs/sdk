// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;

namespace Examples.SDL.Gpu;

internal sealed record CompressedImage(
    int Width,
    int Height,
    byte[] Bytes)
{
    private const int DdsHeaderSize = 128;
    private const int DdsSecondHeaderSize = 20;
    private const int AstcHeaderSize = 16;

    private static ReadOnlySpan<byte> AstcStart => [0x13, 0xAB, 0xA1, 0x5C];

    public static CompressedImage Read(ReadOnlySpan<byte> file)
    {
        if (file.StartsWith("DDS "u8))
        {
            var height = BinaryPrimitives.ReadInt32LittleEndian(file[12..]);
            var width = BinaryPrimitives.ReadInt32LittleEndian(file[16..]);
            var size = BinaryPrimitives.ReadInt32LittleEndian(file[20..]);

            var start = file[84..].StartsWith("DX10"u8) ? DdsHeaderSize + DdsSecondHeaderSize : DdsHeaderSize;
            return new CompressedImage(width, height, file.Slice(start, size).ToArray());
        }

        if (file.StartsWith(AstcStart))
        {
            var width = file[7] | (file[8] << 8) | (file[9] << 16);
            var height = file[10] | (file[11] << 8) | (file[12] << 16);
            return new CompressedImage(width, height, file[AstcHeaderSize..].ToArray());
        }

        throw new InvalidDataException("This is neither a DDS file nor an ASTC file.");
    }
}
