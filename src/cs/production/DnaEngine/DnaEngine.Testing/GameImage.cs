// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing;

/// <summary>
///     What a game's window showed, from <see cref="GameDriver.TakeScreenshot" />.
/// </summary>
[PublicAPI]
public sealed class GameImage
{
    private const int BytesPerPixel = 4;

    private readonly byte[] _pixels;

    /// <summary>
    ///     Gets the width in pixels.
    /// </summary>
    public int Width { get; }

    /// <summary>
    ///     Gets the height in pixels.
    /// </summary>
    public int Height { get; }

    /// <summary>
    ///     Gets the pixels, in rows from the top: red, green, blue and alpha, a byte each.
    /// </summary>
    public ReadOnlyMemory<byte> Pixels => _pixels;

    internal GameImage(
        int width,
        int height,
        byte[] pixels)
    {
        Width = width;
        Height = height;
        _pixels = pixels;
    }

    /// <summary>
    ///     Gets the color of a pixel.
    /// </summary>
    /// <param name="x">The distance from the left.</param>
    /// <param name="y">The distance from the top.</param>
    /// <returns>The color.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There's no such pixel.</exception>
    public Rgba8U GetPixel(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);

        var pixel = _pixels.AsSpan(((y * Width) + x) * BytesPerPixel, BytesPerPixel);
        return new Rgba8U(pixel[0], pixel[1], pixel[2], pixel[3]);
    }

    /// <summary>
    ///     Copies a part of the image.
    /// </summary>
    /// <param name="x">The part's distance from the left.</param>
    /// <param name="y">The part's distance from the top.</param>
    /// <param name="width">The part's width.</param>
    /// <param name="height">The part's height.</param>
    /// <returns>The part.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The part is empty, or not all of it is in the image.</exception>
    public GameImage Crop(
        int x,
        int y,
        int width,
        int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, Width - x);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, Height - y);

        var pixels = new byte[width * height * BytesPerPixel];
        for (var row = 0; row < height; row++)
        {
            _pixels.AsSpan((((y + row) * Width) + x) * BytesPerPixel, width * BytesPerPixel)
                .CopyTo(pixels.AsSpan(row * width * BytesPerPixel));
        }

        return new GameImage(width, height, pixels);
    }

    /// <summary>
    ///     Counts the pixels that aren't the same in another image of the same size.
    /// </summary>
    /// <param name="other">The other image.</param>
    /// <param name="tolerance">
    ///     How far the red, green or blue of a pixel can be from the other's, from 0 to 255, to still be the same.
    /// </param>
    /// <returns>The number of pixels.</returns>
    /// <exception cref="ArgumentException">The images have different sizes.</exception>
    public int CountDifferentPixels(GameImage other, int tolerance = 0)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other.Width != Width || other.Height != Height)
        {
            throw new ArgumentException($"One image is {Width} by {Height}, and the other {other.Width} by {other.Height}.", nameof(other));
        }

        var count = 0;
        for (var i = 0; i < _pixels.Length; i += BytesPerPixel)
        {
            if (Math.Abs(_pixels[i] - other._pixels[i]) > tolerance ||
                Math.Abs(_pixels[i + 1] - other._pixels[i + 1]) > tolerance ||
                Math.Abs(_pixels[i + 2] - other._pixels[i + 2]) > tolerance)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    ///     Saves the image as a PNG file, and makes its folder if there's none.
    /// </summary>
    /// <param name="filePath">The file's path.</param>
    public void SavePng(string filePath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (directory != null)
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = File.Create(filePath);
        PngWriter.Write(stream, Width, Height, _pixels);
    }
}
