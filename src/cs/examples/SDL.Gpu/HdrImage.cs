// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Text;

namespace Examples.SDL.Gpu;

/// <summary>
///     A photo with colors that can be much brighter than white, from a Radiance file (.hdr). It reads the files that most programs write:
///     compressed, with the top row first.
/// </summary>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="Values">Red, green, blue and alpha of each pixel. White is 1.</param>
internal sealed record HdrImage(
    int Width,
    int Height,
    Half[] Values)
{
    public static HdrImage Read(ReadOnlySpan<byte> file)
    {
        if (!file.StartsWith("#?"u8))
        {
            throw new InvalidDataException("This isn't a Radiance file.");
        }

        // Lines of text until an empty one, then the size, such as "-Y 768 +X 512", and then the pixels
        while (ReadLine(ref file).Length > 0)
        {
        }

        var size = ReadLine(ref file).Split(' ');
        if (size is not ["-Y", _, "+X", _])
        {
            throw new InvalidDataException("The rows of this Radiance file aren't from top to bottom, and left to right.");
        }

        var height = int.Parse(size[1], CultureInfo.InvariantCulture);
        var width = int.Parse(size[3], CultureInfo.InvariantCulture);
        var values = new Half[width * height * 4];
        var row = new byte[width * 4];
        for (var y = 0; y < height; y++)
        {
            ReadRow(ref file, row, width);
            for (var x = 0; x < width; x++)
            {
                // The three colors have one exponent together, which is in the fourth byte
                var exponent = row[(width * 3) + x];
                var scale = exponent == 0 ? 0 : MathF.ScaleB(1, exponent - 136);
                var pixel = values.AsSpan(((y * width) + x) * 4, 4);
                pixel[0] = (Half)(row[x] * scale);
                pixel[1] = (Half)(row[width + x] * scale);
                pixel[2] = (Half)(row[(width * 2) + x] * scale);
                pixel[3] = Half.One;
            }
        }

        return new HdrImage(width, height, values);
    }

    private static string ReadLine(ref ReadOnlySpan<byte> file)
    {
        var length = file.IndexOf((byte)'\n');
        if (length < 0)
        {
            throw new InvalidDataException("This Radiance file ends too early.");
        }

        var line = Encoding.ASCII.GetString(file[..length]);
        file = file[(length + 1)..];
        return line;
    }

    // All of the row's red bytes, then green, blue and the exponents
    private static void ReadRow(
        ref ReadOnlySpan<byte> file,
        Span<byte> row,
        int width)
    {
        // Two bytes that are 2, and the width
        if (file[0] != 2 || file[1] != 2 || ((file[2] << 8) | file[3]) != width)
        {
            throw new InvalidDataException("This Radiance file isn't compressed, or in an old way.");
        }

        file = file[4..];
        for (var channel = 0; channel < 4; channel++)
        {
            var remaining = row.Slice(channel * width, width);
            while (remaining.Length > 0)
            {
                // Above 128, it's one byte that repeats. Otherwise it's that many different bytes
                int count = file[0];
                if (count > 128)
                {
                    count -= 128;
                    remaining[..count].Fill(file[1]);
                    file = file[2..];
                }
                else
                {
                    file.Slice(1, count).CopyTo(remaining);
                    file = file[(count + 1)..];
                }

                remaining = remaining[count..];
            }
        }
    }
}
