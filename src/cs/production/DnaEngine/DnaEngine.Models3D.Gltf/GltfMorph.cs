// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed record GltfMorph(
    int Node,
    int FirstVertex,
    GpuModelMorphOffset[][] Targets)
{
    public int VertexCount => Targets[0].Length;
}
