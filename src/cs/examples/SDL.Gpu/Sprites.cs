// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Gpu;

internal sealed class Sprites
{
    public const int Count = 8192;

    private GpuSwapchain? _swapchain;
    private GpuTransferBuffer? _transferBuffer;
    private GpuDataBuffer? _buffer;

    public GpuDataBuffer? Buffer => _buffer;

    public bool TryCreate(
        GpuDevice device,
        GpuSwapchain swapchain,
        GpuDataBufferUsages usages)
    {
        var presentMode = GpuPresentMode.VSync;
        if (swapchain.IsPresentModeSupported(GpuPresentMode.Immediate))
        {
            presentMode = GpuPresentMode.Immediate;
        }
        else if (swapchain.IsPresentModeSupported(GpuPresentMode.Mailbox))
        {
            presentMode = GpuPresentMode.Mailbox;
        }

        _swapchain = swapchain;
        _ = swapchain.SetParameters(GpuSwapchainComposition.SDR, presentMode);

        SDL_srand(1);
        return device.CreateDataBuffer<Sprite>(Count, usages: usages).TryGetValue(out _buffer) &&
               device.CreateUploadTransferBuffer(Unsafe.SizeOf<Sprite>() * Count).TryGetValue(out _transferBuffer);
    }

    public void Update(GpuCommandBuffer commandBuffer, Size windowSize)
    {
        var sprites = MemoryMarshal.Cast<byte, Sprite>(_transferBuffer!.MapAsSpan(isCycled: true));
        for (var i = 0; i < sprites.Length; i++)
        {
            var image = SDL_rand(4);
            var imagePosition = new Vector2(image % 2, image / 2);
            var position = new Vector3(SDL_rand(windowSize.Width), SDL_rand(windowSize.Height), 0);
            var rotation = SDL_randf() * MathF.Tau;
            sprites[i] = new Sprite(position, rotation, new Vector2(32), imagePosition / 2, new Vector2(0.5f), Vector4.One);
        }

        _transferBuffer.Unmap();

        var copyPass = commandBuffer.BeginCopyPass();
        copyPass.UploadToDataBuffer(_transferBuffer, 0, _buffer, 0, _transferBuffer.Size, isCycled: true);
        copyPass.End();
    }

    public void Dispose()
    {
        _ = _swapchain?.SetParameters(GpuSwapchainComposition.SDR, GpuPresentMode.VSync);
        _transferBuffer?.Dispose();
        _buffer?.Dispose();
    }
}
