// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

/// <summary>
///     Defines the texture with the depth and stencil values of a <see cref="GpuRenderPass" />.
/// </summary>
[PublicAPI]
public record struct GpuRenderTargetInfoDepthStencil
{
    /// <summary>
    ///     The texture, created with <see cref="GpuTextureUsages.DepthStencilRenderTarget" />. It has the same size as the color textures.
    /// </summary>
    public GpuTexture? Texture;

    /// <summary>
    ///     The layer of <see cref="Texture" /> to draw into, if it's an array or a cube.
    /// </summary>
    public byte Layer;

    /// <summary>
    ///     The depth to fill the texture with first, if <see cref="LoadOperation" /> is <see cref="GpuRenderTargetLoadOperation.Clear" />.
    /// </summary>
    public float ClearDepth;

    /// <summary>
    ///     What to do with the depth values in the texture before drawing.
    /// </summary>
    public GpuRenderTargetLoadOperation LoadOperation;

    /// <summary>
    ///     What to do with the depth values after drawing.
    /// </summary>
    public GpuRenderTargetStoreOp StoreOp;

    /// <summary>
    ///     What to do with the stencil values in the texture before drawing.
    /// </summary>
    public GpuRenderTargetLoadOperation StencilLoadOperation;

    /// <summary>
    ///     What to do with the stencil values after drawing.
    /// </summary>
    public GpuRenderTargetStoreOp StencilStoreOp;

    /// <summary>
    ///     Determines whether <see cref="Texture" /> is cycled when it is already bound. Its contents are lost, so don't load them.
    /// </summary>
    public bool IsTextureCycled;

    /// <summary>
    ///     The stencil value to fill the texture with first, if <see cref="StencilLoadOperation" /> is <see cref="GpuRenderTargetLoadOperation.Clear" />.
    /// </summary>
    public byte ClearStencil;
}
