// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.SDL;

/// <summary>
///     Represents a collection of texture render-targets that are used in cyclic manner for displaying rendered frames
///     on screen.
/// </summary>
[PublicAPI]
public sealed unsafe class GpuSwapchain : Disposable
{
    private SDL_GPUTexture* _testTexture;

    /// <summary>
    ///     Gets the <see cref="Window" /> instance associated with the swapchain.
    /// </summary>
    public Window Window { get; private set; }

    /// <summary>
    ///     Gets the <see cref="GpuDevice" /> instance associated with the swapchain.
    /// </summary>
    public GpuDevice Device { get; private set; }

    /// <summary>
    ///     Gets the texture format and color-space of the swapchain.
    /// </summary>
    public GpuSwapchainComposition Composition { get; private set; }

    /// <summary>
    ///     Gets the texture format of the swapchain.
    /// </summary>
    public GpuTextureFormat TextureFormat => Texture.Format;

    internal GpuTexture Texture { get; private set; }

    internal GpuSwapchain(GpuDevice device, Window window)
    {
        Device = device;
        Window = window;
        Composition = GpuSwapchainComposition.SDR;
        var format = (GpuTextureFormat)SDL_GetGPUSwapchainTextureFormat(
            (SDL_GPUDevice*)device.Handle, (SDL_Window*)window.Handle);

        // NOTE: Swapchain texture handles are managed by the driver backend.
        //  Width and height are subject to change on the fly as the window could resize, so they are zero here.
        Texture = new GpuTexture(
            device,
            null,
            GpuTextureType.TwoDimensional,
            format,
            0,
            0,
            1,
            1,
            1,
            GpuTextureUsages.ColorRenderTarget,
            isSwapchain: true);
    }

    /// <summary>
    ///     Gets a texture of our own, for an application that a test runs. A real one can't be read back for a screenshot, and waits for the
    ///     screen.
    /// </summary>
    internal bool TryGetTestTexture([NotNullWhen(true)] out GpuTexture? texture)
    {
        // Instead of waiting for the screen: otherwise a test that draws many frames would fill the GPU's queue
        _ = SDL_WaitForGPUIdle(Device.HandleTyped);

        texture = null;
        var size = Window.SizeInPixels;
        if (_testTexture == null || Texture.Width != size.Width || Texture.Height != size.Height)
        {
            var info = default(SDL_GPUTextureCreateInfo);
            info.type = SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D;
            info.format = (SDL_GPUTextureFormat)TextureFormat;
            info.usage = (uint)GpuTextureUsages.ColorRenderTarget;
            info.width = (uint)size.Width;
            info.height = (uint)size.Height;
            info.layer_count_or_depth = 1;
            info.num_levels = 1;
            var newTexture = SDL_CreateGPUTexture(Device.HandleTyped, &info);
            if (newTexture == null)
            {
                Error.NativeFunctionFailed(nameof(SDL_CreateGPUTexture));
                return false;
            }

            ReleaseTestTexture();
            _testTexture = newTexture;
            Texture.UpdateTextureSwapchain(newTexture, size.Width, size.Height);
        }

        texture = Texture;
        return true;
    }

    private void ReleaseTestTexture()
    {
        if (_testTexture != null)
        {
            SDL_ReleaseGPUTexture(Device.HandleTyped, _testTexture);
            _testTexture = null;
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        ReleaseTestTexture();
        SDL_ReleaseWindowFromGPUDevice((SDL_GPUDevice*)Device.Handle, (SDL_Window*)Window.Handle);
        Window = null!;
        Device = null!;
        Texture = null!;
    }
}
