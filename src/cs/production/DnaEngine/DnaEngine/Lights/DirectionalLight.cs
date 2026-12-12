// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public record struct DirectionalLight(Rgba32F Color, float Intensity)
{
    public DirectionalLight()
        : this(Rgba32F.White, 1)
    {
    }
}
