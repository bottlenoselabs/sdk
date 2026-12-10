// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

[PublicAPI]
public readonly record struct GpuModelPart(
    string Name,
    GpuModelMaterial Material,
    Matrix4x4 Transform,
    int FirstIndex,
    int IndexCount,
    int FirstJoint,
    int FirstMorphVertex)
{
    public ImmutableArray<GpuModelLevelOfDetail> LevelsOfDetail { get; init; } = [new(FirstIndex, IndexCount, 0)];

    public Vector3 BoundsMin { get; init; }

    public Vector3 BoundsMax { get; init; }

    public GpuModelLevelOfDetail GetLevelOfDetail(float maximumError)
    {
        if (LevelsOfDetail.IsDefaultOrEmpty)
        {
            return new GpuModelLevelOfDetail(FirstIndex, IndexCount, 0);
        }

        var result = LevelsOfDetail[0];
        foreach (var level in LevelsOfDetail)
        {
            if (!(level.Error <= maximumError))
            {
                break;
            }

            result = level;
        }

        return result;
    }

    public GpuModelLevelOfDetail GetLevelOfDetail(
        Matrix4x4 world,
        Vector3 cameraPosition,
        float fieldOfView,
        float screenHeight)
    {
        var scale = GetLargestScale(world);
        var center = Vector3.Transform((BoundsMin + BoundsMax) / 2, world);
        var radius = Vector3.Distance(BoundsMin, BoundsMax) / 2 * scale;
        var distance = MathF.Max(0, Vector3.Distance(cameraPosition, center) - radius);
        var pixelSize = GpuModelLevelOfDetail.GetPixelSize(distance, fieldOfView, screenHeight);
        return GetLevelOfDetail(scale > 0 ? pixelSize / scale : 0);
    }

    internal static float GetLargestScale(Matrix4x4 matrix)
    {
        var axisX = new Vector3(matrix.M11, matrix.M12, matrix.M13);
        var axisY = new Vector3(matrix.M21, matrix.M22, matrix.M23);
        var axisZ = new Vector3(matrix.M31, matrix.M32, matrix.M33);
        return MathF.Max(axisX.Length(), MathF.Max(axisY.Length(), axisZ.Length()));
    }
}
