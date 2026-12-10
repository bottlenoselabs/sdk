// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class TextureTypeTest(Game game) : GpuExample(game)
{
    private const int ImageCount = 4;
    private const int LevelCount = 2;
    private const int LargeImageSize = 32;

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
            if (!CreateTexture(i).TryGetValue(out _sources[i]) || !CreateTexture(i).TryGetValue(out _destinations[i]))
            {
                return false;
            }
        }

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
        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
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

            LoadOperation = left == 0 ? GpuRenderTargetLoadOperation.Clear : GpuRenderTargetLoadOperation.Load,
            ClearColor = Rgba32F.Black,
            FilterMode = GpuSamplerFilterMode.Nearest
        });
    }

    private Result<GpuTexture> CreateTexture(int typeIndex)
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
        return Device.CreateTexture(textureOptions);
    }

    private bool TryUpload(byte[][] images)
    {
        if (!Device.CreateUploadTransferBuffer(images.Sum(pixels => pixels.Length)).TryGetValue(out var transferBuffer))
        {
            return false;
        }

        using (transferBuffer)
        {
            var bytes = transferBuffer.MapAsSpan();
            if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
            {
                return false;
            }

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

    private bool TryDownload(byte[][] images)
    {
        byte[] expected = [.. images[^2], .. images[^1]];
        if (!Device.CreateDownloadTransferBuffer(expected.Length * Types.Length).TryGetValue(out var transferBuffer))
        {
            return false;
        }

        using (transferBuffer)
        {
            if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
            {
                return false;
            }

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
            if (!commandBuffer.SubmitWithFence().TryGetValue(out var fence))
            {
                return false;
            }

            using (fence)
            {
                if (fence.Wait().IsError)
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
