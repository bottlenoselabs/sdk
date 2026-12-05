// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Reads what a window shows, as RGBA with 4 bytes for each pixel. Windows have no transparency, so neither does it.
/// </summary>
internal static unsafe class TestScreenshot
{
    private const int BytesPerPixel = 4;

    /// <summary>
    ///     Reads the last frame that was drawn into a window.
    /// </summary>
    public static byte[] Take(
        Window window,
        out int width,
        out int height)
    {
        if (window.Swapchain != null)
        {
            return Download(window.Swapchain, out width, out height);
        }

        if (window.Renderer is { HasTestFrame: true })
        {
            var frame = Read(window.Renderer.HandleTyped, null);
            if (frame == null)
            {
                throw new InvalidOperationException($"The renderer's frame can't be read: {Error.GetMessage()}");
            }

            try
            {
                return Convert(frame, out width, out height);
            }
            finally
            {
                SDL_DestroySurface(frame);
            }
        }

        // SDL makes a new one when the window's size changes
        var surface = window.Surface == null ? null : SDL_GetWindowSurface(window.HandleTyped);
        return surface == null ? throw NothingDrawn() : Convert(surface, out width, out height);
    }

    /// <summary>
    ///     Makes a renderer draw everything it was told to, without presenting it.
    /// </summary>
    public static void FinishFrame(SDL_Renderer* renderer)
    {
        var pixel = new SDL_Rect { w = 1, h = 1 };
        SDL_DestroySurface(Read(renderer, &pixel));
    }

    private static SDL_Surface* Read(SDL_Renderer* renderer, SDL_Rect* rectangle)
    {
        // Only the viewport is read, so it has to be all of the window
        var isViewportSet = SDL_RenderViewportSet(renderer);
        SDL_Rect viewport;
        _ = SDL_GetRenderViewport(renderer, &viewport);
        _ = SDL_SetRenderViewport(renderer, null);

        // With a logical size, that's without the bars at the window's sides
        int logicalWidth;
        int logicalHeight;
        SDL_RendererLogicalPresentation presentation;
        _ = SDL_GetRenderLogicalPresentation(renderer, &logicalWidth, &logicalHeight, &presentation);
        _ = SDL_SetRenderLogicalPresentation(renderer, 0, 0, SDL_RendererLogicalPresentation.SDL_LOGICAL_PRESENTATION_DISABLED);
        var surface = SDL_RenderReadPixels(renderer, rectangle);
        _ = SDL_SetRenderLogicalPresentation(renderer, logicalWidth, logicalHeight, presentation);
        _ = SDL_SetRenderViewport(renderer, isViewportSet ? &viewport : null);
        return surface;
    }

    private static byte[] Download(
        GpuSwapchain swapchain,
        out int width,
        out int height)
    {
        var texture = swapchain.Texture;
        width = texture.Width;
        height = texture.Height;
        if (texture.HandleTyped == null)
        {
            throw NothingDrawn();
        }

        var device = swapchain.Device.HandleTyped;
        var format = (SDL_GPUTextureFormat)texture.Format;
        var pitch = width * (int)SDL_GPUTextureFormatTexelBlockSize(format);

        var info = default(SDL_GPUTransferBufferCreateInfo);
        info.usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD;
        info.size = (uint)(pitch * height);
        var buffer = SDL_CreateGPUTransferBuffer(device, &info);
        if (buffer == null)
        {
            throw new InvalidOperationException($"There's no buffer for the screenshot: {Error.GetMessage()}");
        }

        try
        {
            var commandBuffer = SDL_AcquireGPUCommandBuffer(device);
            if (commandBuffer == null)
            {
                throw new InvalidOperationException($"There's no command buffer for the screenshot: {Error.GetMessage()}");
            }

            var source = default(SDL_GPUTextureRegion);
            source.texture = texture.HandleTyped;
            source.w = (uint)width;
            source.h = (uint)height;
            source.d = 1;
            var destination = default(SDL_GPUTextureTransferInfo);
            destination.transfer_buffer = buffer;
            var copyPass = SDL_BeginGPUCopyPass(commandBuffer);
            SDL_DownloadFromGPUTexture(copyPass, &source, &destination);
            SDL_EndGPUCopyPass(copyPass);

            // Everything before it, too
            if (!SDL_SubmitGPUCommandBuffer(commandBuffer) || !SDL_WaitForGPUIdle(device))
            {
                throw new InvalidOperationException($"The GPU didn't copy the screenshot: {Error.GetMessage()}");
            }

            var pixels = SDL_MapGPUTransferBuffer(device, buffer, false);
            if (pixels == null)
            {
                throw new InvalidOperationException($"The screenshot can't be read: {Error.GetMessage()}");
            }

            try
            {
                return Convert(pixels, pitch, SDL_GetPixelFormatFromGPUTextureFormat(format), width, height);
            }
            finally
            {
                SDL_UnmapGPUTransferBuffer(device, buffer);
            }
        }
        finally
        {
            SDL_ReleaseGPUTransferBuffer(device, buffer);
        }
    }

    private static byte[] Convert(
        SDL_Surface* surface,
        out int width,
        out int height)
    {
        width = surface->w;
        height = surface->h;
        return Convert(surface->pixels, surface->pitch, surface->format, width, height);
    }

    private static byte[] Convert(
        void* source,
        int sourcePitch,
        SDL_PixelFormat sourceFormat,
        int width,
        int height)
    {
        var pixels = new byte[width * height * BytesPerPixel];
        fixed (byte* destination = pixels)
        {
            if (!SDL_ConvertPixels(
                    width,
                    height,
                    sourceFormat,
                    source,
                    sourcePitch,
                    SDL_PixelFormat.SDL_PIXELFORMAT_RGBA32,
                    destination,
                    width * BytesPerPixel))
            {
                throw new InvalidOperationException($"The screenshot's format can't be converted: {Error.GetMessage()}");
            }
        }

        for (var i = BytesPerPixel - 1; i < pixels.Length; i += BytesPerPixel)
        {
            pixels[i] = byte.MaxValue;
        }

        return pixels;
    }

    private static InvalidOperationException NothingDrawn()
    {
        return new InvalidOperationException("The game hasn't drawn anything into the window yet. Step a frame first.");
    }
}
