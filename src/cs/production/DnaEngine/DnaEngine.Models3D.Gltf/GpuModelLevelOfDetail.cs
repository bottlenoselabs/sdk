// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     A level of detail of a <see cref="GpuModelPart" />: fewer triangles, over the same vertices, to draw it with when it's far away.
///     Assetyard makes them when it cooks a model. Draw one with
///     <see cref="GpuModelExtensions.DrawModelPart(GpuRenderPass, GpuModelLevelOfDetail, int)" />.
/// </summary>
/// <param name="FirstIndex">The first of its indices in <see cref="GpuModel.IndexBuffer" />.</param>
/// <param name="IndexCount">The number of indices: three for each triangle.</param>
/// <param name="Error">
///     How far its triangles are from the part's own, at most, in the units of the model: 0 for the part's own triangles. When that's less
///     than a pixel on the screen, it looks the same.
/// </param>
[PublicAPI]
public readonly record struct GpuModelLevelOfDetail(
    int FirstIndex,
    int IndexCount,
    float Error)
{
    /// <summary>
    ///     Gets the size of a pixel at a distance from a perspective camera, in the units of the world: the largest error of a level of
    ///     detail that doesn't show.
    /// </summary>
    /// <param name="distance">How far from the camera, along the direction it looks.</param>
    /// <param name="fieldOfView">The camera's vertical field of view, in radians.</param>
    /// <param name="screenHeight">The height of the screen, or of what the camera draws to, in pixels.</param>
    public static float GetPixelSize(
        float distance,
        float fieldOfView,
        float screenHeight)
    {
        var visibleHeight = 2 * distance * MathF.Tan(fieldOfView / 2);
        return visibleHeight / screenHeight;
    }
}
