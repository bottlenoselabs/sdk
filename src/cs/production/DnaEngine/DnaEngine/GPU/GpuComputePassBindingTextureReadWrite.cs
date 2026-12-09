// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public record struct GpuComputePassBindingTextureReadWrite
{
    public GpuTexture Texture;

    public int MipMapLevelIndex;

    public int LayerOrDepthIndex;

    public bool IsCycled;
}
