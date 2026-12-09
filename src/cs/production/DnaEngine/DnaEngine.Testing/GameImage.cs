// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing;

[PublicAPI]
public sealed class GameImage
{
    private const int BytesPerPixel = 4;

    private readonly byte[] _pixels;

    public int Width { get; }

    public int Height { get; }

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

    public Rgba8U GetPixel(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);

        var pixel = _pixels.AsSpan(((y * Width) + x) * BytesPerPixel, BytesPerPixel);
        return new Rgba8U(pixel[0], pixel[1], pixel[2], pixel[3]);
    }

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
