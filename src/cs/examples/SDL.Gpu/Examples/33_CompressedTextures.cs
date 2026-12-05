// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/CompressedTextures.c of SDL_gpu_examples: see README.md
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Draws an image in each compressed format that the GPU can read, and a copy of it. They need much less memory than other textures, and
///     stay compressed there.
/// </summary>
internal sealed class CompressedTextures(Game game) : GpuExample(game)
{
    private const int ImageSize = 256;

    // Computers usually have the BC formats, and phones the ASTC formats. Macs with Apple's chips have both
    private static readonly ImmutableArray<(string Path, GpuTextureFormat Format)> Images =
    [
        ("bcn/BC1.dds", GpuTextureFormat.BC1_RGBA_UNORM),
        ("bcn/BC2.dds", GpuTextureFormat.BC2_RGBA_UNORM),
        ("bcn/BC3.dds", GpuTextureFormat.BC3_RGBA_UNORM),
        ("bcn/BC4.dds", GpuTextureFormat.BC4_R_UNORM),
        ("bcn/BC5.dds", GpuTextureFormat.BC5_RG_UNORM),
        ("bcn/BC6H_S.dds", GpuTextureFormat.BC6H_RGB_FLOAT),
        ("bcn/BC6H_U.dds", GpuTextureFormat.BC6H_RGB_UFLOAT),
        ("bcn/BC7.dds", GpuTextureFormat.BC7_RGBA_UNORM),
        ("bcn/BC1_SRGB.dds", GpuTextureFormat.BC1_RGBA_UNORM_SRGB),
        ("bcn/BC2_SRGB.dds", GpuTextureFormat.BC2_RGBA_UNORM_SRGB),
        ("bcn/BC3_SRGB.dds", GpuTextureFormat.BC3_RGBA_UNORM_SRGB),
        ("bcn/BC7_SRGB.dds", GpuTextureFormat.BC7_RGBA_UNORM_SRGB),

        ("astc/4x4.astc", GpuTextureFormat.ASTC_4x4_UNORM),
        ("astc/5x4.astc", GpuTextureFormat.ASTC_5x4_UNORM),
        ("astc/5x5.astc", GpuTextureFormat.ASTC_5x5_UNORM),
        ("astc/6x5.astc", GpuTextureFormat.ASTC_6x5_UNORM),
        ("astc/6x6.astc", GpuTextureFormat.ASTC_6x6_UNORM),
        ("astc/8x5.astc", GpuTextureFormat.ASTC_8x5_UNORM),
        ("astc/8x6.astc", GpuTextureFormat.ASTC_8x6_UNORM),
        ("astc/8x8.astc", GpuTextureFormat.ASTC_8x8_UNORM),
        ("astc/10x5.astc", GpuTextureFormat.ASTC_10x5_UNORM),
        ("astc/10x6.astc", GpuTextureFormat.ASTC_10x6_UNORM),
        ("astc/10x8.astc", GpuTextureFormat.ASTC_10x8_UNORM),
        ("astc/10x10.astc", GpuTextureFormat.ASTC_10x10_UNORM),
        ("astc/12x10.astc", GpuTextureFormat.ASTC_12x10_UNORM),
        ("astc/12x12.astc", GpuTextureFormat.ASTC_12x12_UNORM)
    ];

    // Without one for the formats that the GPU doesn't have
    private readonly GpuTexture?[] _textures = new GpuTexture?[Images.Length];
    private readonly GpuTexture?[] _copies = new GpuTexture?[Images.Length];
    private int _index;
    private bool _isDownloadSame = true;

    public override string Status
    {
        get
        {
            var support = _textures[_index] == null ? "which this GPU doesn't have" : $"downloads are {(_isDownloadSame ? "the same" : "different")}";
            return $"{Images[_index].Path}, {support} (Left and Right)";
        }
    }

    public override bool TryStart()
    {
        for (var i = 0; i < Images.Length; i++)
        {
            var (path, format) = Images[i];
            if (!Device.IsTextureFormatSupported(format, GpuTextureType.TwoDimensional, GpuTextureUsages.Sampler))
            {
                continue;
            }

            var image = CompressedImage.Read(File.ReadAllBytes(Game.Assets.GetFullPath($"Images/{path}")));
            if (!TryCreateTexture(image, format, out _textures[i]) ||
                !TryCreateTexture(image, format, out _copies[i]) ||
                !TryCopyAndCompare(image, _textures[i]!, _copies[i]!))
            {
                return false;
            }
        }

        return true;
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Left)
        {
            _index = (_index + Images.Length - 1) % Images.Length;
        }
        else if (e.Key == KeyboardKey.Right)
        {
            _index = (_index + 1) % Images.Length;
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

        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = Rgba32F.White,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.End();

        if (_textures[_index] is { } texture && _copies[_index] is { } copy)
        {
            Blit(commandBuffer, texture, swapchainTexture, 0);
            Blit(commandBuffer, copy, swapchainTexture, swapchainTexture.Width - ImageSize);
        }

        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        for (var i = 0; i < Images.Length; i++)
        {
            _textures[i]?.Dispose();
            _copies[i]?.Dispose();
        }
    }

    private static void Blit(
        GpuCommandBuffer commandBuffer,
        GpuTexture source,
        GpuTexture destination,
        int left)
    {
        commandBuffer.BlitTexture(new GpuBlitInfo
        {
            Source = new GpuBlitInfoTextureRegion
            {
                Texture = source,
                Bounds = new Rectangle { Width = ImageSize, Height = ImageSize }
            },
            Destination = new GpuBlitInfoTextureRegion
            {
                Texture = destination,
                Bounds = new Rectangle { X = left, Width = ImageSize, Height = ImageSize }
            },
            LoadOperation = GpuRenderTargetLoadOperation.Load,
            FilterMode = GpuSamplerFilterMode.Nearest
        });
    }

    private bool TryCreateTexture(
        CompressedImage image,
        GpuTextureFormat format,
        [NotNullWhen(true)] out GpuTexture? texture)
    {
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = format,
            Usage = GpuTextureUsages.Sampler,
            Width = image.Width,
            Height = image.Height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        return Device.TryCreateTexture(textureOptions, out texture);
    }

    // To the GPU, from one texture to the other there, and back
    private bool TryCopyAndCompare(
        CompressedImage image,
        GpuTexture texture,
        GpuTexture copy)
    {
        if (!Device.TryCreateUploadTransferBuffer(image.Bytes.Length, out var uploadBuffer))
        {
            return false;
        }

        using (uploadBuffer)
        {
            if (!Device.TryCreateDownloadTransferBuffer(image.Bytes.Length, out var downloadBuffer))
            {
                return false;
            }

            using (downloadBuffer)
            {
                image.Bytes.CopyTo(uploadBuffer.MapAsSpan());
                uploadBuffer.Unmap();

                var copyLocation = new GpuTextureLocation { Texture = copy };
                var commandBuffer = Device.GetCommandBuffer();
                var copyPass = commandBuffer.BeginCopyPass();
                copyPass.UploadToTexture(uploadBuffer, 0, texture, image.Width, image.Height);
                copyPass.CopyTexture(new GpuTextureLocation { Texture = texture }, copyLocation, image.Width, image.Height);
                copyPass.DownloadFromTexture(copyLocation, image.Width, image.Height, downloadBuffer);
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

                _isDownloadSame &= downloadBuffer.MapAsSpan().SequenceEqual(image.Bytes);
                downloadBuffer.Unmap();
                return true;
            }
        }
    }
}
