// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed record GltfModel(
    ImmutableArray<GpuModelVertex[]> VertexArrays,
    ImmutableArray<uint[]> IndexArrays,
    ImmutableArray<GltfPart> Parts,
    Vector3 BoundsMin,
    Vector3 BoundsMax,
    ImmutableArray<GltfMaterial> Materials,
    ImmutableArray<GltfImage> Images,
    GltfNode[] Nodes,
    int[] NodeOrder,
    GltfJoint[] Joints,
    ImmutableArray<GltfMorph> Morphs,
    ImmutableArray<GltfAnimation> Animations,
    ImmutableArray<string> Ignored)
{
    public ImmutableArray<GltfJointBox> JointBoxes { get; init; } = [];

    public int MorphOffsetCount => Morphs.IsEmpty ? 1 : checked(Morphs[^1].FirstVertex + Morphs[^1].VertexCount);
}
