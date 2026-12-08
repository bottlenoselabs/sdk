// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     A part of a <see cref="GpuModel" /> that's drawn at once: the faces of one object that have the same material.
/// </summary>
/// <param name="Name">The object's name, such as in Blender. An object with several materials has several parts.</param>
/// <param name="Material">How the part looks.</param>
/// <param name="Transform">Where the part is in the model at rest, for drawing it without a <see cref="GpuModelPose" />.</param>
/// <param name="FirstIndex">The first of the part's indices in <see cref="GpuModel.IndexBuffer" />.</param>
/// <param name="IndexCount">The number of indices: three for each triangle.</param>
/// <param name="FirstJoint">
///     The first of the part's joints in a <see cref="GpuModelPose" />, for the vertex shader to add to <see cref="GpuModelVertex.Joints" />.
/// </param>
/// <param name="FirstMorphVertex">
///     The first of the part's morph target offsets in a <see cref="GpuModelPose" />, for the vertex shader to add to
///     <see cref="GpuModelVertex.MorphVertex" />. 0 when the part has no morph targets.
/// </param>
[PublicAPI]
public sealed record GpuModelPart(
    string Name,
    GpuModelMaterial Material,
    Matrix4x4 Transform,
    int FirstIndex,
    int IndexCount,
    int FirstJoint,
    int FirstMorphVertex)
{
    /// <summary>
    ///     Gets the part's levels of detail, from the finest, the part's own triangles, to the coarsest, each with about half the
    ///     triangles of the one before. Only the first when Assetyard made none, such as for a part with few triangles.
    /// </summary>
    public ImmutableArray<GpuModelLevelOfDetail> LevelsOfDetail { get; init; } = [new(FirstIndex, IndexCount, 0)];

    /// <summary>
    ///     Gets the lowest X, Y and Z of the part in the model at rest.
    /// </summary>
    public Vector3 BoundsMin { get; init; }

    /// <summary>
    ///     Gets the highest X, Y and Z of the part in the model at rest.
    /// </summary>
    public Vector3 BoundsMax { get; init; }

    /// <summary>
    ///     Gets the coarsest of the part's levels of detail whose triangles are at most <paramref name="maximumError" /> from the part's
    ///     own, in the units of the model.
    /// </summary>
    /// <param name="maximumError">The largest error that doesn't show, such as the size of a pixel where the part is.</param>
    public GpuModelLevelOfDetail GetLevelOfDetail(float maximumError)
    {
        if (LevelsOfDetail.IsDefaultOrEmpty)
        {
            return new GpuModelLevelOfDetail(FirstIndex, IndexCount, 0);
        }

        var result = LevelsOfDetail[0];
        foreach (var level in LevelsOfDetail)
        {
            // From the finest to the coarsest, so the errors only grow. An error that isn't a number gets the finest
            if (!(level.Error <= maximumError))
            {
                break;
            }

            result = level;
        }

        return result;
    }

    /// <summary>
    ///     Gets the level of detail to draw the part with, seen from a perspective camera: the coarsest whose triangles are less than a
    ///     pixel from where the part's own would be on the screen.
    /// </summary>
    /// <param name="world">Where the model is in the world.</param>
    /// <param name="cameraPosition">Where the camera is in the world.</param>
    /// <param name="fieldOfView">The camera's vertical field of view, in radians.</param>
    /// <param name="screenHeight">The height of the screen, or of what the camera draws to, in pixels.</param>
    public GpuModelLevelOfDetail GetLevelOfDetail(
        Matrix4x4 world,
        Vector3 cameraPosition,
        float fieldOfView,
        float screenHeight)
    {
        // The nearest the part can be: the distance to a sphere around it
        var scale = GetLargestScale(world);
        var center = Vector3.Transform((BoundsMin + BoundsMax) / 2, world);
        var radius = Vector3.Distance(BoundsMin, BoundsMax) / 2 * scale;
        var distance = MathF.Max(0, Vector3.Distance(cameraPosition, center) - radius);
        var pixelSize = GpuModelLevelOfDetail.GetPixelSize(distance, fieldOfView, screenHeight);
        return GetLevelOfDetail(scale > 0 ? pixelSize / scale : 0);
    }

    /// <summary>
    ///     Gets how much a matrix makes things larger, at most: the length of its longest axis.
    /// </summary>
    internal static float GetLargestScale(Matrix4x4 matrix)
    {
        var axisX = new Vector3(matrix.M11, matrix.M12, matrix.M13);
        var axisY = new Vector3(matrix.M21, matrix.M22, matrix.M23);
        var axisZ = new Vector3(matrix.M31, matrix.M32, matrix.M33);
        return MathF.Max(axisX.Length(), MathF.Max(axisY.Length(), axisZ.Length()));
    }
}
