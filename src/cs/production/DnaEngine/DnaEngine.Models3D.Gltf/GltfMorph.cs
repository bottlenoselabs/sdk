// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     The morph targets of a part, which a pose mixes by the weights of the part's node.
/// </summary>
/// <param name="Node">The index of the node that has the weights.</param>
/// <param name="FirstVertex">The first of the part's vertices among those of all morphs in a pose.</param>
/// <param name="Targets">The offsets of each vertex, for each target.</param>
internal sealed record GltfMorph(
    int Node,
    int FirstVertex,
    GpuModelMorphOffset[][] Targets)
{
    public int VertexCount => Targets[0].Length;
}
