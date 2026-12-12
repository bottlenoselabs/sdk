// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class GpuSwapchain : Disposable
{
    private SDL_GPUTexture* _testTexture;
    private long _waitTimestampSpan;

    public Window Window { get; private set; }

    public GpuDevice Device { get; private set; }

    public GpuSwapchainComposition Composition { get; private set; }

    public GpuPresentMode PresentMode { get; private set; }

    public GpuTextureFormat TextureFormat => Texture.Format;

    internal GpuTexture Texture { get; private set; }

    internal GpuSwapchain(GpuDevice device, Window window)
    {
        Device = device;
        Window = window;
        Composition = GpuSwapchainComposition.SDR;
        PresentMode = GpuPresentMode.VSync;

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

    internal void AddWait(long timestampSpan)
    {
        _waitTimestampSpan += timestampSpan;
    }

    internal TimeSpan TakeWaitTime()
    {
        var time = Stopwatch.GetElapsedTime(0, _waitTimestampSpan);
        _waitTimestampSpan = 0;
        return time;
    }

    public bool IsCompositionSupported(GpuSwapchainComposition composition)
    {
        return SDL_WindowSupportsGPUSwapchainComposition(
            Device.HandleTyped, Window.HandleTyped, (SDL_GPUSwapchainComposition)composition);
    }

    public bool IsPresentModeSupported(GpuPresentMode presentMode)
    {
        return SDL_WindowSupportsGPUPresentMode(Device.HandleTyped, Window.HandleTyped, (SDL_GPUPresentMode)presentMode);
    }

    public Result SetParameters(GpuSwapchainComposition composition, GpuPresentMode presentMode)
    {
        if (!SDL_SetGPUSwapchainParameters(
                Device.HandleTyped,
                Window.HandleTyped,
                (SDL_GPUSwapchainComposition)composition,
                (SDL_GPUPresentMode)presentMode))
        {
            return Error.NativeFunctionFailed(nameof(SDL_SetGPUSwapchainParameters));
        }

        Composition = composition;
        PresentMode = presentMode;

        ReleaseTestTexture();
        Texture.ResetSwapchain(GetTextureFormat());
        return Result.Success;
    }

    internal bool TryGetTestTexture([NotNullWhen(true)] out GpuTexture? texture)
    {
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

    protected override void Dispose(bool isDisposing)
    {
        ReleaseTestTexture();
        SDL_ReleaseWindowFromGPUDevice((SDL_GPUDevice*)Device.Handle, (SDL_Window*)Window.Handle);
        Window = null!;
        Device = null!;
        Texture = null!;
    }
}
