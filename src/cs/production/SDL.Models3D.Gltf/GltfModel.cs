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
/// <param name="Ignored">What the file has that isn't loaded, such as "textures".</param>
internal sealed record GltfModel(
    GpuModelVertex[] Vertices,
    uint[] Indices,
    ImmutableArray<GpuModelPart> Parts,
    Vector3 BoundsMin,
    Vector3 BoundsMax,
    ImmutableArray<string> Ignored);
