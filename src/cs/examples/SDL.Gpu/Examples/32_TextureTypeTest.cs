// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/TextureTypeTest.c of SDL_gpu_examples: see README.md
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Copies an image and its smaller version from each type of texture to each type. The original is on the left and the copy on the right,
///     and they always look the same. It's a test of SDL, more than an example of what to do.
/// </summary>
internal sealed class TextureTypeTest(Game game) : GpuExample(game)
{
    // Each level of the textures has four images, in two rows
    private const int ImageCount = 4;
    private const int LevelCount = 2;
    private const int LargeImageSize = 32;

    // Which layer of each level is used, or which slice of a 3D texture. Its second level only has one
    private static readonly ImmutableArray<(string Name, GpuTextureType Type, int LayerCount, int[] Layers)> Types =
    [
        ("2D", GpuTextureType.TwoDimensional, 1, [0, 0]),
        ("2D array", GpuTextureType.TwoDimensionalArray, 2, [1, 1]),
        ("3D", GpuTextureType.ThreeDimensional, 2, [1, 0]),
        ("cube", GpuTextureType.Cube, 6, [1, 1]),
        ("cube array", GpuTextureType.CubeArray, 12, [7, 7])
    ];

    private readonly GpuTexture?[] _sources = new GpuTexture?[Types.Length];
    private readonly GpuTexture?[] _destinations = new GpuTexture?[Types.Length];
    private int _sourceIndex;
    private int _destinationIndex;
    private bool _isDownloadSame;

    public override string Status =>
        $"{Types[_sourceIndex].Name} to {Types[_destinationIndex].Name} (Left and Right), downloads are {(_isDownloadSame ? "the same" : "different")}";

    public override bool TryStart()
    {
        for (var i = 0; i < Types.Length; i++)
        {
            if (!TryCreateTexture(i, out _sources[i]) || !TryCreateTexture(i, out _destinations[i]))
            {
                return false;
            }
        }

        // The small version of each image comes after its large one
        var images = new byte[ImageCount * LevelCount][];
        for (var i = 0; i < ImageCount; i++)
        {
            if (!Game.TryLoadPixels($"Images/cube{i}.bmp", out images[i * LevelCount]!) ||
                !Game.TryLoadPixels($"Images/cube{i}mip1.bmp", out images[(i * LevelCount) + 1]!))
            {
                return false;
            }
        }

        return TryUpload(images) && TryDownload(images);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Left)
        {
            _sourceIndex = (_sourceIndex + 1) % Types.Length;
        }
        else if (e.Key == KeyboardKey.Right)
        {
            _destinationIndex = (_destinationIndex + 1) % Types.Length;
        }
    }

    public override void OnDraw()
    {
        var commandBuffer = Device.GetCommandBuffer();
        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
            // The window is minimized, for example: nothing to draw into this frame
            commandBuffer.Submit();
            return;
        }

        var (source, destination) = (_sources[_sourceIndex]!, _destinations[_destinationIndex]!);
        var copyPass = commandBuffer.BeginCopyPass();
        for (var level = 0; level < LevelCount; level++)
        {
            for (var image = 0; image < ImageCount; image++)
            {
                var size = LargeImageSize >> level;
                copyPass.CopyTexture(
                    GetLocation(source, _sourceIndex, level, image),
                    GetLocation(destination, _destinationIndex, level, image),
                    size,
                    size);
            }
        }

        copyPass.End();

        // Both levels of both textures, next to each other
        for (var level = 0; level < LevelCount; level++)
        {
            var left = level * 128;
            Blit(commandBuffer, source, _sourceIndex, level, swapchainTexture, left);
            Blit(commandBuffer, destination, _destinationIndex, level, swapchainTexture, 256 + left);
        }

        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        for (var i = 0; i < Types.Length; i++)
        {
            _sources[i]?.Dispose();
            _destinations[i]?.Dispose();
        }
    }

    // Where one of the four images is
    private static GpuTextureLocation GetLocation(
        GpuTexture texture,
        int typeIndex,
        int level,
        int image)
    {
        var (_, type, _, layers) = Types[typeIndex];
        var is3D = type == GpuTextureType.ThreeDimensional;
        var size = LargeImageSize >> level;
        return new GpuTextureLocation
        {
            Texture = texture,
            MipMapLevel = level,
            Layer = is3D ? 0 : layers[level],
            X = image % 2 * size,
            Y = image / 2 * size,
            Z = is3D ? layers[level] : 0
        };
    }

    // Twice as large as they are
    private static void Blit(
        GpuCommandBuffer commandBuffer,
        GpuTexture texture,
        int typeIndex,
        int level,
        GpuTexture swapchainTexture,
        int left)
    {
        var size = LargeImageSize * 2 >> level;
        commandBuffer.BlitTexture(new GpuBlitInfo
        {
            Source = new GpuBlitInfoTextureRegion
            {
                Texture = texture,
                MipMapLevel = level,
                LayerOrDepthPlane = Types[typeIndex].Layers[level],
                Bounds = new Rectangle { Width = size, Height = size }
            },
            Destination = new GpuBlitInfoTextureRegion
            {
                Texture = swapchainTexture,
                Bounds = new Rectangle { X = left, Width = size * 2, Height = size * 2 }
            },

            // The first one clears the window
            LoadOperation = left == 0 ? GpuRenderTargetLoadOperation.Clear : GpuRenderTargetLoadOperation.Load,
            ClearColor = Rgba32F.Black,
            FilterMode = GpuSamplerFilterMode.Nearest
        });
    }

    private bool TryCreateTexture(int typeIndex, [NotNullWhen(true)] out GpuTexture? texture)
    {
        var (_, type, layerCount, _) = Types[typeIndex];
        using var textureOptions = new GpuTextureOptions
        {
            Type = type,
            Format = GpuTextureFormat.R8G8B8A8_UNORM,
            Usage = GpuTextureUsages.Sampler,
            Width = LargeImageSize * 2,
            Height = LargeImageSize * 2,
            LayersCountOrDepth = layerCount,
            MipmapLevelsCount = LevelCount
        };
        return Device.TryCreateTexture(textureOptions, out texture);
    }

    // All images into all of the textures that are copied from
    private bool TryUpload(byte[][] images)
    {
        if (!Device.TryCreateUploadTransferBuffer(images.Sum(pixels => pixels.Length), out var transferBuffer))
        {
            return false;
        }

        using (transferBuffer)
        {
            var bytes = transferBuffer.MapAsSpan();
            var commandBuffer = Device.GetCommandBuffer();
            var copyPass = commandBuffer.BeginCopyPass();
            var offset = 0;
            for (var i = 0; i < images.Length; i++)
            {
                images[i].CopyTo(bytes[offset..]);
                var (image, level) = (i / LevelCount, i % LevelCount);
                var size = LargeImageSize >> level;
                for (var type = 0; type < Types.Length; type++)
                {
                    copyPass.UploadToTexture(transferBuffer, offset, GetLocation(_sources[type]!, type, level, image), size, size);
                }

                offset += images[i].Length;
            }

            transferBuffer.Unmap();
            copyPass.End();
            commandBuffer.Submit();
            return true;
        }
    }

    // The last image from each of those textures, to compare it with what was uploaded
    private bool TryDownload(byte[][] images)
    {
        byte[] expected = [.. images[^2], .. images[^1]];
        if (!Device.TryCreateDownloadTransferBuffer(expected.Length * Types.Length, out var transferBuffer))
        {
            return false;
        }

        using (transferBuffer)
        {
            var commandBuffer = Device.GetCommandBuffer();
            var copyPass = commandBuffer.BeginCopyPass();
            for (var type = 0; type < Types.Length; type++)
            {
                var offset = type * expected.Length;
                for (var level = 0; level < LevelCount; level++)
                {
                    var size = LargeImageSize >> level;
                    copyPass.DownloadFromTexture(GetLocation(_sources[type]!, type, level, ImageCount - 1), size, size, transferBuffer, offset);
                    offset += images[^2].Length;
                }
            }

            copyPass.End();
            if (!commandBuffer.TrySubmitWithFence(out var fence))
            {
                return false;
            }

            using (fence)
            {
                if (!fence.TryWait())
                {
                    return false;
                }
            }

            var bytes = transferBuffer.MapAsSpan();
            _isDownloadSame = true;
            for (var type = 0; type < Types.Length; type++)
            {
                _isDownloadSame &= bytes.Slice(type * expected.Length, expected.Length).SequenceEqual(expected);
            }

            transferBuffer.Unmap();
            return true;
        }
    }
}
