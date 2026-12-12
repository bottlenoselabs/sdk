// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[Singleton]
public record struct SkyLight(
    Rgba32F SkyColor,
    Rgba32F GroundColor,
    float Intensity)
{
    public SkyLight()
        : this(new Rgba32F(0.45f, 0.55f, 0.7f, 1), new Rgba32F(0.2f, 0.18f, 0.15f, 1), 1)
    {
    }
}
