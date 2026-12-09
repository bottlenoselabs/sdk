// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public record struct GpuTextureLocation
{
    public GpuTexture Texture;

    public int MipMapLevel;

    public int Layer;

    public int X;

    public int Y;

    public int Z;
}
