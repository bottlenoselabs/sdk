// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL.Models3D.Gltf;

/// <summary>
///     What <see cref="GltfReader" /> reads from a .glb file, ready to copy to the GPU.
/// </summary>
/// <param name="Vertices">The vertices of all parts.</param>
/// <param name="Indices">The indices of all parts.</param>
/// <param name="Parts">The parts.</param>
/// <param name="BoundsMin">The lowest X, Y and Z.</param>
/// <param name="BoundsMax">The highest X, Y and Z.</param>
/// <param name="Nodes">The objects and bones.</param>
/// <param name="NodeOrder">The nodes' indices, each after its parent's.</param>
/// <param name="Joints">The joints of all parts.</param>
/// <param name="Animations">The animations.</param>
/// <param name="Ignored">What the file has that isn't loaded, such as "textures".</param>
internal sealed record GltfModel(
    GpuModelVertex[] Vertices,
    uint[] Indices,
    ImmutableArray<GpuModelPart> Parts,
    Vector3 BoundsMin,
    Vector3 BoundsMax,
    GltfNode[] Nodes,
    int[] NodeOrder,
    GltfJoint[] Joints,
    ImmutableArray<GpuModelAnimation> Animations,
    ImmutableArray<string> Ignored);
