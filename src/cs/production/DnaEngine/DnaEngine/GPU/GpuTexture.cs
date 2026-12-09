// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class GpuTexture : GpuResource<SDL_GPUTexture>
{
    private readonly bool _isSwapchain;

    public GpuTextureType Type { get; private set; }

    public GpuTextureFormat Format { get; private set; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public int LayersCountOrDepth { get; private set; }

    public int MipMapLevelsCount { get; private set; }

    public int SamplesCount { get; private set; }

    public GpuTextureUsages Usages { get; private set; }

    internal string? AssetName { get; set; }

    internal GpuTexture(
        GpuDevice device,
        SDL_GPUTexture* handle,
        GpuTextureType type,
        GpuTextureFormat format,
        int width,
        int height,
        int layersCountOrDepth,
        int mipMapLevelCount,
        int sampleCount,
        GpuTextureUsages usages,
        bool isSwapchain = false)
        : base(device, handle)
    {
        Type = type;
        Format = format;
        Width = width;
        Height = height;
        LayersCountOrDepth = layersCountOrDepth;
        MipMapLevelsCount = mipMapLevelCount;
        SamplesCount = sampleCount;
        Usages = usages;
        _isSwapchain = isSwapchain;
    }

    public new void Dispose()
    {
        if (_isSwapchain)
        {
            return;
        }

        base.Dispose();
    }

    internal void UpdateTextureSwapchain(
        SDL_GPUTexture* handle,
        int width,
        int height)
    {
        Handle = (IntPtr)handle;
        HandleTyped = handle;
        Width = width;
        Height = height;
    }

    internal void ResetSwapchain(GpuTextureFormat format)
    {
        Format = format;
        UpdateTextureSwapchain(null, 0, 0);
    }

    internal void Exchange(GpuTexture other)
    {
        var handle = HandleTyped;
        var (format, width, height, levelCount) = (Format, Width, Height, MipMapLevelsCount);
        SetTexture(other.HandleTyped, other.Format, other.Width, other.Height, other.MipMapLevelsCount);
        other.SetTexture(handle, format, width, height, levelCount);
    }

    protected override void Dispose(bool isDisposing)
    {
        if (AssetName != null)
        {
            Device.UntrackAsset(this);
        }

        if (!_isSwapchain)
        {
            SDL_ReleaseGPUTexture(Device.HandleTyped, HandleTyped);
        }

        base.Dispose(isDisposing);
    }

    private void SetTexture(
        SDL_GPUTexture* handle,
        GpuTextureFormat format,
        int width,
        int height,
        int levelCount)
    {
        Handle = (IntPtr)handle;
        HandleTyped = handle;
        Format = format;
        Width = width;
        Height = height;
        MipMapLevelsCount = levelCount;
    }
}
