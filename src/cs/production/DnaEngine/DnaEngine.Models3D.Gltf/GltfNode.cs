// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     A node of a .glb file: an object, or a bone.
/// </summary>
/// <param name="Parent">The index of the node it moves with, or -1.</param>
/// <param name="Rest">Where it is relative to its parent, when it isn't animated.</param>
/// <param name="Matrix">The same as a matrix, for nodes that have one instead. Those can't be animated.</param>
/// <param name="MorphWeights">How much of each of its mesh's morph targets it has, when it isn't animated.</param>
/// <param name="MorphNames">The names of those morph targets, when the file has them.</param>
internal sealed record GltfNode(
    int Parent,
    GltfTransform Rest,
    Matrix4x4? Matrix,
    ImmutableArray<float> MorphWeights,
    ImmutableArray<string> MorphNames)
{
    public GltfNode(
        int parent,
        GltfTransform rest,
        Matrix4x4? matrix)
        : this(parent, rest, matrix, [], [])
    {
    }
}
