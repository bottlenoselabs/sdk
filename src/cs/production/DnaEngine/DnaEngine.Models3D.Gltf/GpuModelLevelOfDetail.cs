// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

[PublicAPI]
public readonly record struct GpuModelLevelOfDetail(
    int FirstIndex,
    int IndexCount,
    float Error)
{
    public static float GetPixelSize(
        float distance,
        float fieldOfView,
        float screenHeight)
    {
        var visibleHeight = 2 * distance * MathF.Tan(fieldOfView / 2);
        return visibleHeight / screenHeight;
    }
}
