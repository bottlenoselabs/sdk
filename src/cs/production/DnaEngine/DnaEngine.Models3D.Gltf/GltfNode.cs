// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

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
