// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Shaders;

public sealed class Texture2D
{
    private readonly int _width;
    private readonly int _height;
    private readonly Vector4[] _pixels;

    public Texture2D(
        int width,
        int height,
        ReadOnlySpan<Vector4> pixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (pixels.Length != (long)width * height)
        {
            throw new ArgumentException($"A texture of {width} x {height} has {(long)width * height} pixels, and not {pixels.Length}.", nameof(pixels));
        }

        _width = width;
        _height = height;
        _pixels = pixels.ToArray();
    }

    internal (int Width, int Height) Size => (_width, _height);

    public bool IsLinear { get; init; }

    public bool IsClamped { get; init; }

    [Hlsl("Sample")]
    public Vector4 Sample(Vector2 texCoord)
    {
        return Sample(texCoord, IsClamped);
    }

    [Hlsl("SampleLevel")]
    public Vector4 SampleLevel(Vector2 texCoord, float level)
    {
        return Sample(texCoord);
    }

    internal Vector4 Sample(Vector2 texCoord, bool isClamped)
    {
        var position = texCoord * new Vector2(_width, _height);
        if (!IsLinear)
        {
            return GetPixel((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), isClamped);
        }

        var fromFirstCenter = position - new Vector2(0.5f);
        var x = (int)MathF.Floor(fromFirstCenter.X);
        var y = (int)MathF.Floor(fromFirstCenter.Y);
        var amount = fromFirstCenter - new Vector2(x, y);
        var top = Vector4.Lerp(GetPixel(x, y, isClamped), GetPixel(x + 1, y, isClamped), amount.X);
        var bottom = Vector4.Lerp(GetPixel(x, y + 1, isClamped), GetPixel(x + 1, y + 1, isClamped), amount.X);
        return Vector4.Lerp(top, bottom, amount.Y);
    }

    private static int GetIndex(
        int index,
        int size,
        bool isClamped)
    {
        if (isClamped)
        {
            return Math.Clamp(index, 0, size - 1);
        }

        var remainder = index % size;
        return remainder < 0 ? remainder + size : remainder;
    }

    private Vector4 GetPixel(
        int x,
        int y,
        bool isClamped)
    {
        return _pixels[(GetIndex(y, _height, isClamped) * _width) + GetIndex(x, _width, isClamped)];
    }
}
