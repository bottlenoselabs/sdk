// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     A texture with its sampler, as a parameter of a shader's constructor. The first one is in slot 0 of the fragment stage, or of a
///     compute shader, the next one in slot 1, and so on: the game binds a texture and a sampler to each.
/// </summary>
/// <remarks>
///     The constructor and properties are for running a shader on the CPU, such as in a test. On the GPU, the game's sampler decides how
///     the texture is read. The properties have the same defaults as the game engine's <c>GpuSamplerOptions</c>.
/// </remarks>
public sealed class Texture2D
{
    private readonly int _width;
    private readonly int _height;
    private readonly Vector4[] _pixels;

    /// <summary>
    ///     Initializes a new instance of the <see cref="Texture2D" /> class, to run a shader on the CPU. It has no mipmaps.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="pixels">The colors as the shader gets them, usually from 0 to 1: the top row from left to right, then the next.</param>
    /// <exception cref="ArgumentException">There aren't as many pixels as the size says.</exception>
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

    /// <summary>
    ///     Gets the size in pixels.
    /// </summary>
    internal (int Width, int Height) Size => (_width, _height);

    /// <summary>
    ///     Gets a value indicating whether the colors of the 4 nearest pixels are mixed, instead of using the nearest one.
    /// </summary>
    public bool IsLinear { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the pixels at the edge go on outside of the texture, instead of repeating the texture.
    /// </summary>
    public bool IsClamped { get; init; }

    /// <summary>
    ///     Gets the color at a position, from 0, 0 at the top left to 1, 1 at the bottom right. Only for the fragment stage, where the GPU
    ///     chooses the mipmap: it compares the position with those of the pixels next to it.
    /// </summary>
    /// <param name="texCoord">The position.</param>
    /// <returns>The color.</returns>
    [Hlsl("Sample")]
    public Vector4 Sample(Vector2 texCoord)
    {
        return Sample(texCoord, IsClamped);
    }

    /// <summary>
    ///     Gets the color at a position, from 0, 0 at the top left to 1, 1 at the bottom right, in a mipmap that the shader chooses. Compute
    ///     shaders can only use this one.
    /// </summary>
    /// <param name="texCoord">The position.</param>
    /// <param name="level">The mipmap: 0 is the texture in its full size. On the CPU there's only that one.</param>
    /// <returns>The color.</returns>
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

        // A pixel's own color is at its center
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

        // The remainder of a negative number is negative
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
