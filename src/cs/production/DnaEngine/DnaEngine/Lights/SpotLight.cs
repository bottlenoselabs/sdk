// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public record struct SpotLight(
    Rgba32F Color,
    float Intensity,
    float Range,
    float InnerAngle,
    float OuterAngle)
{
    public SpotLight()
        : this(Rgba32F.White, 1, 10, 0, MathF.PI / 4)
    {
    }
}
