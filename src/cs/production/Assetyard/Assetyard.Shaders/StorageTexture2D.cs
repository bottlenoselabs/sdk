// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Shaders;

public sealed class StorageTexture2D
{
    private readonly int _width;
    private readonly int _height;
    private readonly Vector4[] _pixels;

    public StorageTexture2D(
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

    public Vector4 Read(UInt2 position)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position.X, (uint)_width, nameof(position));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position.Y, (uint)_height, nameof(position));
        return _pixels[(int)((position.Y * _width) + position.X)];
    }
}
