// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;

namespace Examples.SDL.Gpu;

/// <summary>
///     An image in a compressed format, from a DDS file (.dds) or an ASTC file (.astc). The GPU reads the bytes as they are. A DDS file can
///     have smaller versions of the image too, which this leaves out.
/// </summary>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="Bytes">The blocks of pixels.</param>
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

            // The newer formats have a second header
            var start = file[84..].StartsWith("DX10"u8) ? DdsHeaderSize + DdsSecondHeaderSize : DdsHeaderSize;
            return new CompressedImage(width, height, file.Slice(start, size).ToArray());
        }

        if (file.StartsWith(AstcStart))
        {
            // The size has 3 bytes for each direction
            var width = file[7] | (file[8] << 8) | (file[9] << 16);
            var height = file[10] | (file[11] << 8) | (file[12] << 16);
            return new CompressedImage(width, height, file[AstcHeaderSize..].ToArray());
        }

        throw new InvalidDataException("This is neither a DDS file nor an ASTC file.");
    }
}
