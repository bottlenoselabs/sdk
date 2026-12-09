// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public record struct GpuBlitInfoTextureRegion
{
    public GpuTexture Texture;

    public int MipMapLevel;

    public int LayerOrDepthPlane;

    public Rectangle Bounds;
}
