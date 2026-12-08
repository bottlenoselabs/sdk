// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Represents a GPU resource that holds one or many layers of structured texture elements, called texels, and the
///     related information such as how many texels there are and how they are encoded and organized.
/// </summary>
[PublicAPI]
public sealed unsafe class GpuTexture : GpuResource<SDL_GPUTexture>
{
    private readonly bool _isSwapchain;

    /// <summary>
    ///     Gets the <see cref="GpuTextureType" /> of the texture.
    /// </summary>
    public GpuTextureType Type { get; private set; }

    /// <summary>
    ///     Gets the <see cref="GpuTextureFormat" /> of the texture.
    /// </summary>
    public GpuTextureFormat Format { get; private set; }

    /// <summary>
    ///     Gets the number of texels in the X axis of the texture.
    /// </summary>
    public int Width { get; private set; }

    /// <summary>
    ///     Gets the number of texels in the Y axis of the texture.
    /// </summary>
    public int Height { get; private set; }

    /// <summary>
    ///     Gets the layer count (number of textures) or depth (number of texels in the Z axis) of the texture.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <see cref="LayersCountOrDepth" /> is treated as a layer count on 2D array textures, and as a depth value
    ///         on 3D textures.
    ///     </para>
    /// </remarks>
    public int LayersCountOrDepth { get; private set; }

    /// <summary>
    ///     Gets the number of mipmap levels of the texture.
    /// </summary>
    public int MipMapLevelsCount { get; private set; }

    /// <summary>
    ///     Gets the number of samples per texel of the render target texture.
    /// </summary>
    /// <remarks>
    ///     <para><see cref="SamplesCount" /> only applies if the texture is used as a render target.</para>
    /// </remarks>
    public int SamplesCount { get; private set; }

    /// <summary>
    ///     Gets the usages of the texture.
    /// </summary>
    public GpuTextureUsages Usages { get; private set; }

    /// <summary>
    ///     Gets or sets the name of the asset that the texture was loaded from, for hot reload; or null.
    /// </summary>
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

    /// <inheritdoc cref="Disposable.Dispose()" />
    public new void Dispose()
    {
        // NOTE: Swapchain texture handles are managed by the driver backend.
        //  So in this case, we do nothing; the object instance can't be disposed through the public API.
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

    /// <summary>
    ///     Exchanges the GPU's textures with another, which can have another format, size and number of mipmaps: for hot reload, which
    ///     disposes the other one, with this one's previous texture, after. Shaders sample the reloaded one from the next time that it's
    ///     bound, and SDL releases the previous one when the GPU is done with it.
    /// </summary>
    internal void Exchange(GpuTexture other)
    {
        var handle = HandleTyped;
        var (format, width, height, levelCount) = (Format, Width, Height, MipMapLevelsCount);
        SetTexture(other.HandleTyped, other.Format, other.Width, other.Height, other.MipMapLevelsCount);
        other.SetTexture(handle, format, width, height, levelCount);
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        if (AssetName != null)
        {
            Device.UntrackAsset(this);
        }

        // The garbage collector also gets here, after the swapchain's window is closed. SDL has freed the texture with the window then, and
        // releasing it again would crash the next time that a command buffer is submitted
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
