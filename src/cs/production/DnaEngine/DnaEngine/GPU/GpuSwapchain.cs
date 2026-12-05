// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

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
    ///     Gets when the window shows the frames that are drawn into it.
    /// </summary>
    public GpuPresentMode PresentMode { get; private set; }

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
        PresentMode = GpuPresentMode.VSync;

        // NOTE: Swapchain texture handles are managed by the driver backend.
        //  Width and height are subject to change on the fly as the window could resize, so they are zero here.
        Texture = new GpuTexture(
            device,
            null,
            GpuTextureType.TwoDimensional,
            GetTextureFormat(),
            0,
            0,
            1,
            1,
            1,
            GpuTextureUsages.ColorRenderTarget,
            isSwapchain: true);
    }

    /// <summary>
    ///     Checks whether the window can use a texture format and color-space, on the display where it is now.
    /// </summary>
    /// <param name="composition">The texture format and color-space.</param>
    /// <returns><c>true</c> if the window can use it; otherwise, <c>false</c>.</returns>
    public bool IsCompositionSupported(GpuSwapchainComposition composition)
    {
        return SDL_WindowSupportsGPUSwapchainComposition(
            Device.HandleTyped, Window.HandleTyped, (SDL_GPUSwapchainComposition)composition);
    }

    /// <summary>
    ///     Checks whether the window can use a <see cref="GpuPresentMode" />.
    /// </summary>
    /// <param name="presentMode">The <see cref="GpuPresentMode" />.</param>
    /// <returns><c>true</c> if the window can use it; otherwise, <c>false</c>.</returns>
    public bool IsPresentModeSupported(GpuPresentMode presentMode)
    {
        return SDL_WindowSupportsGPUPresentMode(Device.HandleTyped, Window.HandleTyped, (SDL_GPUPresentMode)presentMode);
    }

    /// <summary>
    ///     Attempts to change the texture format and color-space of the swapchain, and when the window shows its frames.
    /// </summary>
    /// <param name="composition">The texture format and color-space. See <see cref="IsCompositionSupported" />.</param>
    /// <param name="presentMode">When the window shows its frames. See <see cref="IsPresentModeSupported" />.</param>
    /// <returns><c>true</c> if they were successfully changed; otherwise, <c>false</c>, and the swapchain stays as it was.</returns>
    /// <remarks>
    ///     <para>
    ///         Call it between frames, and not while a command buffer has the swapchain's texture. It waits for the GPU.
    ///     </para>
    ///     <para>
    ///         Another <paramref name="composition" /> changes <see cref="TextureFormat" />. A <see cref="GpuGraphicsPipeline" /> is for one
    ///         format, so those that draw into the window have to be created again.
    ///     </para>
    /// </remarks>
    public bool TrySetParameters(GpuSwapchainComposition composition, GpuPresentMode presentMode)
    {
        if (!SDL_SetGPUSwapchainParameters(
                Device.HandleTyped,
                Window.HandleTyped,
                (SDL_GPUSwapchainComposition)composition,
                (SDL_GPUPresentMode)presentMode))
        {
            Error.NativeFunctionFailed(nameof(SDL_SetGPUSwapchainParameters));
            return false;
        }

        Composition = composition;
        PresentMode = presentMode;

        // The next frame gets a texture with the new format
        ReleaseTestTexture();
        Texture.ResetSwapchain(GetTextureFormat());
        return true;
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

    private GpuTextureFormat GetTextureFormat()
    {
        return (GpuTextureFormat)SDL_GetGPUSwapchainTextureFormat(Device.HandleTyped, Window.HandleTyped);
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
