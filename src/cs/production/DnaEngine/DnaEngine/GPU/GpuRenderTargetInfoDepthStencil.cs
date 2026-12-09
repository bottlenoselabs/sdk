// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public record struct GpuRenderTargetInfoDepthStencil
{
    public GpuTexture? Texture;

    public byte Layer;

    public float ClearDepth;

    public GpuRenderTargetLoadOperation LoadOperation;

    public GpuRenderTargetStoreOp StoreOp;

    public GpuRenderTargetLoadOperation StencilLoadOperation;

    public GpuRenderTargetStoreOp StencilStoreOp;

    public bool IsTextureCycled;

    public byte ClearStencil;
}
