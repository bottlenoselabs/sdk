// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     A texture that a compute shader writes, as a parameter of its constructor. The first one is in slot 0 of those that it writes, the
///     next one in slot 1, and so on: the game gives a texture for each when it begins the compute pass.
/// </summary>
/// <remarks>
///     <para>
///         A shader can't read it: not all GPUs can, for most formats. The constructor and <see cref="GetPixel" /> are for running a shader on the CPU,
///         such as in a test. There, the colors stay as they were written. On the GPU, the texture's format decides how precise they are,
///         and whether they can be less than 0 or more than 1.
///     </para>
///     <para>
///         The threads of a shader run at the same time, in any order. Each should only write pixels of its own.
///     </para>
/// </remarks>
/// <param name="width">The width in pixels, to run a shader on the CPU.</param>
/// <param name="height">The height in pixels, to run a shader on the CPU.</param>
public sealed class WritableTexture2D(int width, int height)
{
    private readonly int _width = width;
    private readonly int _height = height;
    private readonly Vector4[] _pixels = new Vector4[width * height];

    /// <summary>
    ///     Writes the color of a pixel. On the GPU, what a position outside of the texture does isn't defined. On the CPU, it's an exception.
    /// </summary>
    /// <param name="position">The position, from 0, 0 at the top left.</param>
    /// <param name="color">The color.</param>
    public void Write(UInt2 position, Vector4 color)
    {
        _pixels[GetIndex(position)] = color;
    }

    /// <summary>
    ///     Gets the color that was written to a pixel. Only on the CPU, such as in a test: a shader can't use it.
    /// </summary>
    /// <param name="position">The position, from 0, 0 at the top left.</param>
    /// <returns>The color, or 0 when nothing was written to the pixel.</returns>
    public Vector4 GetPixel(UInt2 position)
    {
        return _pixels[GetIndex(position)];
    }

    private int GetIndex(UInt2 position)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position.X, (uint)_width, nameof(position));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position.Y, (uint)_height, nameof(position));
        return (int)((position.Y * _width) + position.X);
    }
}
