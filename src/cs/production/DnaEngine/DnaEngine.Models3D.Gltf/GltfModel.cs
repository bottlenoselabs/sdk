// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     What <see cref="GltfReader" /> reads from a .glb file, ready to copy to the GPU.
/// </summary>
/// <param name="VertexArrays">The vertices of all parts, in one or more arrays that come after each other on the GPU.</param>
/// <param name="IndexArrays">The indices of all parts, in the same way. They count from the first array's first vertex.</param>
/// <param name="Parts">The parts.</param>
/// <param name="BoundsMin">The lowest X, Y and Z.</param>
/// <param name="BoundsMax">The highest X, Y and Z.</param>
/// <param name="Materials">The materials of the parts.</param>
/// <param name="Images">The images of the materials' textures.</param>
/// <param name="Nodes">The objects and bones.</param>
/// <param name="NodeOrder">The nodes' indices, each after its parent's.</param>
/// <param name="Joints">The joints of all parts.</param>
/// <param name="Morphs">The morph targets of the parts that have them.</param>
/// <param name="Animations">The animations.</param>
/// <param name="Ignored">What the file has that isn't loaded, such as "textures with a second UV map".</param>
internal sealed record GltfModel(
    ImmutableArray<GpuModelVertex[]> VertexArrays,
    ImmutableArray<uint[]> IndexArrays,
    ImmutableArray<GpuModelPart> Parts,
    Vector3 BoundsMin,
    Vector3 BoundsMax,
    ImmutableArray<GpuModelMaterial> Materials,
    ImmutableArray<GltfImage> Images,
    GltfNode[] Nodes,
    int[] NodeOrder,
    GltfJoint[] Joints,
    ImmutableArray<GltfMorph> Morphs,
    ImmutableArray<GpuModelAnimation> Animations,
    ImmutableArray<string> Ignored)
{
    /// <summary>
    ///     Gets the number of offsets in a pose. The first is 0, for all vertices without morph targets.
    /// </summary>
    public int MorphOffsetCount => Morphs.IsEmpty ? 1 : checked(Morphs[^1].FirstVertex + Morphs[^1].VertexCount);
}
