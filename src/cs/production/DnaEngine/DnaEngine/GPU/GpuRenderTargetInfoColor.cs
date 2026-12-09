// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public record struct GpuRenderTargetInfoColor
{
    public GpuTexture? Texture;

    public int MipMapLevel;

    public int LayerOrDepthPlane;

    public Rgba32F ClearColor;

    public GpuRenderTargetLoadOperation LoadOperation;

    public GpuRenderTargetStoreOp StoreOp;

    public GpuTexture? ResolveTexture;

    public int ResolveMipMapLevel;

    public int ResolveLayer;

    public bool IsTextureCycled;

    public bool IsResolveTextureCycled;
}
