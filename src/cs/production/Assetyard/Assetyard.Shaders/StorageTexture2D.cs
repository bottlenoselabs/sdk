// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     A texture without a sampler, as a parameter of a shader's constructor: the shader reads its pixels one by one. The first one is in
///     slot 0 of those without a sampler, the next one in slot 1, and so on.
/// </summary>
/// <remarks>
///     The constructor is for running a shader on the CPU, such as in a test.
/// </remarks>
public sealed class StorageTexture2D
{
    private readonly int _width;
    private readonly int _height;
    private readonly Vector4[] _pixels;

    /// <summary>
    ///     Initializes a new instance of the <see cref="StorageTexture2D" /> class, to run a shader on the CPU.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="pixels">The colors as the shader gets them, usually from 0 to 1: the top row from left to right, then the next.</param>
    /// <exception cref="ArgumentException">There aren't as many pixels as the size says.</exception>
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

    /// <summary>
    ///     Gets the color of a pixel, in the texture's full size. On the GPU, what a position outside of the texture gives isn't defined. On the
    ///     CPU, it's an exception.
    /// </summary>
    /// <param name="position">The position, from 0, 0 at the top left.</param>
    /// <returns>The color.</returns>
    public Vector4 Read(UInt2 position)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position.X, (uint)_width, nameof(position));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position.Y, (uint)_height, nameof(position));
        return _pixels[(int)((position.Y * _width) + position.X)];
    }
}
