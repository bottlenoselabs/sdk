// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public record struct GpuBlitInfo
{
    public GpuBlitInfoTextureRegion Source;

    public GpuBlitInfoTextureRegion Destination;

    public GpuRenderTargetLoadOperation LoadOperation;

    public Rgba32F ClearColor;

    public FlipMode FlipMode;

    public GpuSamplerFilterMode FilterMode;

    public bool IsDestinationTextureCycled;
}
