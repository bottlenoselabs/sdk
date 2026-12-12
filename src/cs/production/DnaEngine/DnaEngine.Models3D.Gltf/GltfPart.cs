// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed record GltfPart(
    string Name,
    GltfMaterial Material,
    Matrix4x4 Transform,
    int FirstIndex,
    int IndexCount,
    int FirstJoint,
    int FirstMorphVertex)
{
    public ImmutableArray<GpuModelLevelOfDetail> LevelsOfDetail { get; init; } = [new(FirstIndex, IndexCount, 0)];

    public Vector3 BoundsMin { get; init; }

    public Vector3 BoundsMax { get; init; }

    public int FirstJointBox { get; init; }

    public int JointBoxCount { get; init; }
}
