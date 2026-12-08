// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Makes the mipmaps of a texture, from images of 8-bit red, green, blue and alpha: each half as wide and high as the one before,
///     rounded down, and at least 1 pixel.
/// </summary>
internal static class Mipmaps
{
    // From each byte of sRGB to the light it is, from 0 to 1
    private static readonly float[] SrgbToLinear = CreateSrgbToLinear();

    /// <summary>
    ///     Makes the next level from a level. Each of its pixels is the average of the area of the level that it covers: two pixels
    ///     across and down, or three when the level has an odd width or height, of which the outer ones count for what they cover.
    /// </summary>
    /// <param name="pixels">The level: red, green, blue and alpha for each pixel, from the top left.</param>
    /// <param name="width">The level's width in pixels.</param>
    /// <param name="height">The level's height in pixels.</param>
    /// <param name="kind">What the image holds, which decides how pixels are averaged.</param>
    /// <returns>The next level, its width and height from <see cref="GetNextSize" />.</returns>
    public static byte[] Halve(
        ReadOnlySpan<byte> pixels,
        int width,
        int height,
        TextureKind kind)
    {
        var (nextWidth, nextHeight) = GetNextSize(width, height);
        var columns = GetCoverage(width, nextWidth);
        var rows = GetCoverage(height, nextHeight);
        var next = new byte[nextWidth * nextHeight * 4];
        for (var y = 0; y < nextHeight; y++)
        {
            for (var x = 0; x < nextWidth; x++)
            {
                var area = new Area(width, columns[x], rows[y]);
                var pixel = next.AsSpan(((y * nextWidth) + x) * 4, 4);
                switch (kind)
                {
                    case TextureKind.Color:
                        AverageColors(pixels, area, pixel);
                        break;
                    case TextureKind.Normal:
                        AverageDirections(pixels, area, pixel);
                        break;
                    default:
                        AverageValues(pixels, area, pixel);
                        break;
                }
            }
        }

        return next;
    }

    /// <summary>
    ///     Gets the width and height of the level after one of this width and height.
    /// </summary>
    public static (int Width, int Height) GetNextSize(int width, int height)
    {
        return (Math.Max(1, width / 2), Math.Max(1, height / 2));
    }

    // Weighted by opacity, so a pixel that can't be seen doesn't change the color, unless none can be seen. As light: the average of
    // black and white is the gray that's half as bright, which isn't 128 in sRGB
    private static void AverageColors(
        ReadOnlySpan<byte> pixels,
        Area area,
        Span<byte> pixel)
    {
        var colorSum = Vector3.Zero;
        var visibleColorSum = Vector3.Zero;
        var opacitySum = 0f;
        var weightSum = 0f;
        for (var i = 0; i < area.Count; i++)
        {
            var source = pixels.Slice(area.GetOffset(i), 4);
            var weight = area.GetWeight(i);
            var color = new Vector3(SrgbToLinear[source[0]], SrgbToLinear[source[1]], SrgbToLinear[source[2]]);
            var opacity = source[3] / 255f;
            colorSum += color * weight;
            visibleColorSum += color * (opacity * weight);
            opacitySum += opacity * weight;
            weightSum += weight;
        }

        var averageColor = opacitySum > 0 ? visibleColorSum / opacitySum : colorSum / weightSum;
        pixel[0] = ToSrgbByte(averageColor.X);
        pixel[1] = ToSrgbByte(averageColor.Y);
        pixel[2] = ToSrgbByte(averageColor.Z);
        pixel[3] = ToByte(opacitySum / weightSum);
    }

    // Each channel on its own
    private static void AverageValues(
        ReadOnlySpan<byte> pixels,
        Area area,
        Span<byte> pixel)
    {
        var sum = Vector4.Zero;
        var weightSum = 0f;
        for (var i = 0; i < area.Count; i++)
        {
            var source = pixels.Slice(area.GetOffset(i), 4);
            var weight = area.GetWeight(i);
            sum += new Vector4(source[0], source[1], source[2], source[3]) * weight;
            weightSum += weight;
        }

        var average = sum / weightSum / 255f;
        pixel[0] = ToByte(average.X);
        pixel[1] = ToByte(average.Y);
        pixel[2] = ToByte(average.Z);
        pixel[3] = ToByte(average.W);
    }

    // As directions, from X and Y: Z is worked out as shaders do, so a map that doesn't have it in blue works too. Bumps that point every
    // way make a shorter average, which is made 1 long again
    private static void AverageDirections(
        ReadOnlySpan<byte> pixels,
        Area area,
        Span<byte> pixel)
    {
        var directionSum = Vector3.Zero;
        for (var i = 0; i < area.Count; i++)
        {
            var source = pixels.Slice(area.GetOffset(i), 4);
            var slope = (new Vector2(source[0], source[1]) / 255f * 2) - Vector2.One;
            var up = MathF.Sqrt(MathF.Max(0, 1 - Vector2.Dot(slope, slope)));
            directionSum += new Vector3(slope, up) * area.GetWeight(i);
        }

        var direction = directionSum.LengthSquared() > 0 ? Vector3.Normalize(directionSum) : Vector3.UnitZ;
        var color = (direction + Vector3.One) / 2;
        pixel[0] = ToByte(color.X);
        pixel[1] = ToByte(color.Y);
        pixel[2] = ToByte(color.Z);
        pixel[3] = 255;
    }

    // For each pixel of the next level, which pixels of a row or column of the level it covers, and how much of each. In units of a
    // nextSize-th of a pixel, so it's exact: then it's never more than three pixels
    private static Coverage[] GetCoverage(int size, int nextSize)
    {
        var coverage = new Coverage[nextSize];
        for (var i = 0; i < nextSize; i++)
        {
            var start = i * size;
            var end = (i + 1) * size;
            var first = start / nextSize;
            var last = (end - 1) / nextSize;
            coverage[i] = new Coverage(
                first,
                last - first + 1,
                GetCovered(first, start, end, nextSize),
                GetCovered(first + 1, start, end, nextSize),
                GetCovered(first + 2, start, end, nextSize));
        }

        return coverage;
    }

    // How much of a pixel lies between start and end
    private static float GetCovered(
        int pixel,
        int start,
        int end,
        int nextSize)
    {
        var covered = Math.Min((pixel + 1) * nextSize, end) - Math.Max(pixel * nextSize, start);
        return Math.Max(0, covered) / (float)nextSize;
    }

    private static byte ToByte(float value)
    {
        return (byte)MathF.Round(Math.Clamp(value, 0, 1) * 255);
    }

    private static byte ToSrgbByte(float light)
    {
        var clamped = Math.Clamp(light, 0, 1);
        var srgb = clamped <= 0.0031308f ? clamped * 12.92f : (1.055f * MathF.Pow(clamped, 1 / 2.4f)) - 0.055f;
        return ToByte(srgb);
    }

    private static float[] CreateSrgbToLinear()
    {
        var table = new float[256];
        for (var i = 0; i < table.Length; i++)
        {
            var srgb = i / 255f;
            table[i] = srgb <= 0.04045f ? srgb / 12.92f : MathF.Pow((srgb + 0.055f) / 1.055f, 2.4f);
        }

        return table;
    }

    // Which pixels of a row or column a pixel of the next level covers: Count of them from First, and how much of each
    private readonly record struct Coverage(
        int First,
        int Count,
        float FirstWeight,
        float SecondWeight,
        float ThirdWeight)
    {
        public float GetWeight(int index)
        {
            return index switch
            {
                0 => FirstWeight,
                1 => SecondWeight,
                _ => ThirdWeight
            };
        }
    }

    // The pixels of a level that one pixel of the next level covers: what's averaged. Each has an offset in the level's bytes, and a weight
    private readonly record struct Area(
        int Width,
        Coverage Columns,
        Coverage Rows)
    {
        public int Count => Columns.Count * Rows.Count;

        public int GetOffset(int index)
        {
            var x = Columns.First + (index % Columns.Count);
            var y = Rows.First + (index / Columns.Count);
            return ((y * Width) + x) * 4;
        }

        public float GetWeight(int index)
        {
            return Columns.GetWeight(index % Columns.Count) * Rows.GetWeight(index / Columns.Count);
        }
    }
}
