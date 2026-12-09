// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal static unsafe class GltfImageDecoder
{
    private const int MaxSize = 16384;

    private static ReadOnlySpan<byte> PngSignature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    public static (int Width, int Height) GetSize(GltfImage image)
    {
        var file = image.File.Span;
        var (width, height) = IsPng(file) && file.Length >= 24
            ? (BinaryPrimitives.ReadUInt32BigEndian(file[16..]), BinaryPrimitives.ReadUInt32BigEndian(file[20..]))
            : GetJpegSize(file);
        if (width == 0 || height == 0)
        {
            throw new InvalidDataException($"The image {image.Name} isn't a PNG or JPEG file, or it's damaged.");
        }

        return width <= MaxSize && height <= MaxSize
            ? ((int)width, (int)height)
            : throw new InvalidDataException($"The image {image.Name} is {width} by {height} pixels; the most is {MaxSize} by {MaxSize}.");
    }

    public static void Decode(
        GltfImage image,
        int width,
        int height,
        Span<byte> pixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pixels.Length, checked(width * height * 4));
        fixed (byte* file = image.File.Span)
        fixed (byte* destination = pixels)
        {
            var isDecoded = IsPng(image.File.Span)
                ? DecodePng(file, image.File.Length, width, height, destination)
                : (bool)SDL_ConvertPixels(
                    width,
                    height,
                    SDL_PixelFormat.SDL_PIXELFORMAT_MJPG,
                    file,
                    image.File.Length,
                    SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888,
                    destination,
                    width * 4);
            if (!isDecoded)
            {
                throw new InvalidDataException($"The image {image.Name} can't be read: {Error.GetMessage()}");
            }
        }
    }

    private static bool DecodePng(
        byte* file,
        int length,
        int width,
        int height,
        byte* destination)
    {
        var surface = SDL_LoadPNG_IO(SDL_IOFromMem(file, (ulong)length), true);
        if (surface == null)
        {
            return false;
        }

        var target = SDL_CreateSurfaceFrom(width, height, SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888, destination, width * 4);
        var isDecoded = target != null && surface->w == width && surface->h == height &&
                        SDL_SetSurfaceBlendMode(surface, SDL_BLENDMODE_NONE) && SDL_BlitSurface(surface, null, target, null);
        SDL_DestroySurface(target);
        SDL_DestroySurface(surface);
        return isDecoded;
    }

    private static bool IsPng(ReadOnlySpan<byte> file)
    {
        return file.StartsWith(PngSignature);
    }

    private static (uint Width, uint Height) GetJpegSize(ReadOnlySpan<byte> file)
    {
        if (!file.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8]))
        {
            return default;
        }

        for (var offset = 2; offset + 9 <= file.Length;)
        {
            if (file[offset] != 0xFF)
            {
                return default;
            }

            var marker = file[offset + 1];
            if (marker == 0xFF)
            {
                offset++;
                continue;
            }

            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                return (BinaryPrimitives.ReadUInt16BigEndian(file[(offset + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(file[(offset + 5)..]));
            }

            offset += 2 + BinaryPrimitives.ReadUInt16BigEndian(file[(offset + 2)..]);
        }

        return default;
    }
}
