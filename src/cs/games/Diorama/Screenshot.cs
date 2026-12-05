// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Diorama;

/// <summary>
///     Draws a frame into a texture instead of the window, and saves it to a .bmp file, with SDL's bindings directly; the idiomatic API
///     can't read textures back.
/// </summary>
internal static unsafe class Screenshot
{
    public static bool TrySave(
        GpuDevice device,
        GpuTextureFormat format,
        int width,
        int height,
        string filePath,
        Action<GpuCommandBuffer, GpuTexture> draw)
    {
        using var options = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = format,
            Usage = GpuTextureUsages.ColorRenderTarget,
            Width = width,
            Height = height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        if (!device.TryCreateTexture(options, out var texture))
        {
            return false;
        }

        using (texture)
        {
            var info = default(SDL_GPUTransferBufferCreateInfo);
            info.usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD;
            info.size = (uint)(width * height * 4);
            var buffer = SDL_CreateGPUTransferBuffer(device.HandleTyped, &info);
            if (buffer == null)
            {
                return false;
            }

            var commandBuffer = device.GetCommandBuffer();
            draw(commandBuffer, texture);

            var source = default(SDL_GPUTextureRegion);
            source.texture = texture.HandleTyped;
            source.w = (uint)width;
            source.h = (uint)height;
            source.d = 1;
            var destination = default(SDL_GPUTextureTransferInfo);
            destination.transfer_buffer = buffer;
            var copyPass = SDL_BeginGPUCopyPass(commandBuffer.HandleTyped);
            SDL_DownloadFromGPUTexture(copyPass, &source, &destination);
            SDL_EndGPUCopyPass(copyPass);
            commandBuffer.Submit();
            SDL_WaitForGPUIdle(device.HandleTyped);

            var pixels = SDL_MapGPUTransferBuffer(device.HandleTyped, buffer, false);
            var isSaved = pixels != null && TrySave(pixels, format, width, height, filePath);
            SDL_UnmapGPUTransferBuffer(device.HandleTyped, buffer);
            SDL_ReleaseGPUTransferBuffer(device.HandleTyped, buffer);
            return isSaved;
        }
    }

    private static bool TrySave(
        void* pixels,
        GpuTextureFormat format,
        int width,
        int height,
        string filePath)
    {
        var pixelFormat = SDL_GetPixelFormatFromGPUTextureFormat((SDL_GPUTextureFormat)format);
        var surface = SDL_CreateSurfaceFrom(width, height, pixelFormat, pixels, width * 4);
        if (surface == null)
        {
            return false;
        }

        fixed (byte* filePathPointer = Encoding.UTF8.GetBytes(filePath + '\0'))
        {
            var isSaved = SDL_SaveBMP(surface, filePathPointer);
            SDL_DestroySurface(surface);
            return isSaved;
        }
    }
}
