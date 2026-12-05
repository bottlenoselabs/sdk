// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

/// <summary>
///     Defines a texture that a <see cref="GpuRenderPass" /> draws colors to.
/// </summary>
[PublicAPI]
public record struct GpuRenderTargetInfoColor
{
    /// <summary>
    ///     The texture to draw to, created with <see cref="GpuTextureUsages.ColorRenderTarget" />, or a window's swapchain texture.
    /// </summary>
    public GpuTexture? Texture;

    /// <summary>
    ///     The index of the mip map level to draw to.
    /// </summary>
    public int MipMapLevel;

    /// <summary>
    ///     The index of the layer to draw to, or of the slice of a 3D texture.
    /// </summary>
    public int LayerOrDepthPlane;

    /// <summary>
    ///     The color to fill the texture with first, if <see cref="LoadOperation" /> is <see cref="GpuRenderTargetLoadOperation.Clear" />.
    /// </summary>
    public Rgba32F ClearColor;

    /// <summary>
    ///     What to do with the contents of the texture before drawing.
    /// </summary>
    public GpuRenderTargetLoadOperation LoadOperation;

    /// <summary>
    ///     What to do with the result after drawing.
    /// </summary>
    public GpuRenderTargetStoreOp StoreOp;

    /// <summary>
    ///     The texture that gets the result of a multi-sample texture, if <see cref="StoreOp" /> resolves it.
    /// </summary>
    public GpuTexture? ResolveTexture;

    /// <summary>
    ///     The index of the mip map level of <see cref="ResolveTexture" /> to write to.
    /// </summary>
    public int ResolveMipMapLevel;

    /// <summary>
    ///     The index of the layer of <see cref="ResolveTexture" /> to write to.
    /// </summary>
    public int ResolveLayer;

    /// <summary>
    ///     Determines whether <see cref="Texture" /> is cycled when it is already bound. Its contents are lost, so don't load them.
    /// </summary>
    public bool IsTextureCycled;

    /// <summary>
    ///     Determines whether <see cref="ResolveTexture" /> is cycled when it is already bound.
    /// </summary>
    public bool IsResolveTextureCycled;
}
