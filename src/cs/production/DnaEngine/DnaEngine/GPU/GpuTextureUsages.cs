// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[Flags]
public enum GpuTextureUsages
{
    None = 0,

    Sampler = 1 << 0,

    ColorRenderTarget = 1 << 1,

    DepthStencilRenderTarget = 1 << 2,

    GraphicsStorageRead = 1 << 3,

    ComputeStorageRead = 1 << 4,

    ComputeStorageWrite = 1 << 5,

    ComputeStorageSimultaneousReadWrite = 1 << 6
}
