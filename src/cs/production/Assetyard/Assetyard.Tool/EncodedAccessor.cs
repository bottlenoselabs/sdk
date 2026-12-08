// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

/// <summary>
///     An accessor as <see cref="ModelMeshes" /> writes it: what its elements are, and their bytes, compressed with
///     KHR_meshopt_compression or not. Made by <see cref="MeshEncoding" />.
/// </summary>
internal sealed class EncodedAccessor
{
    /// <summary>
    ///     Gets the component type: one of <see cref="GltfAccessors" />' constants.
    /// </summary>
    public required int ComponentType { get; init; }

    /// <summary>
    ///     Gets the accessor's type, such as VEC3.
    /// </summary>
    public required string Type { get; init; }

    /// <summary>
    ///     Gets whether the components are integers that stand for numbers from 0 or -1 to 1.
    /// </summary>
    public bool IsNormalized { get; init; }

    /// <summary>
    ///     Gets the number of elements.
    /// </summary>
    public required int Count { get; init; }

    /// <summary>
    ///     Gets how far apart the elements are in the buffer view, in bytes: their size, or more, to a multiple of 4 for vertices.
    /// </summary>
    public required int Stride { get; init; }

    /// <summary>
    ///     Gets the compressed elements, or null when they aren't compressed.
    /// </summary>
    public byte[]? Compressed { get; init; }

    /// <summary>
    ///     Gets the elements when they aren't compressed, <see cref="Stride" /> bytes apart.
    /// </summary>
    public byte[]? Elements { get; init; }

    /// <summary>
    ///     Gets how they're compressed: KHR_meshopt_compression's mode, ATTRIBUTES, TRIANGLES or INDICES.
    /// </summary>
    public string Mode { get; init; } = MeshEncoding.AttributesMode;

    /// <summary>
    ///     Gets the filter that a loader applies after it decompresses them, such as OCTAHEDRAL, or NONE.
    /// </summary>
    public string Filter { get; init; } = MeshEncoding.NoFilter;

    /// <summary>
    ///     Gets the buffer view's target, <see cref="MeshEncoding.VertexTarget" /> or <see cref="MeshEncoding.IndexTarget" />; or
    ///     null, for other data.
    /// </summary>
    public int? Target { get; init; }

    /// <summary>
    ///     Gets whether the elements' values are the same as before, so the accessor keeps its bounds; when not, it gets
    ///     <see cref="Minimum" /> and <see cref="Maximum" />, or none.
    /// </summary>
    public bool KeepsBounds { get; init; }

    /// <summary>
    ///     Gets the least value of each component, as a loader decodes it; or null.
    /// </summary>
    public float[]? Minimum { get; init; }

    /// <summary>
    ///     Gets the greatest value of each component, as a loader decodes it; or null.
    /// </summary>
    public float[]? Maximum { get; init; }
}
