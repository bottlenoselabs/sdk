// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

/// <summary>
///     Another shape of a <see cref="MeshObject" /> that it can change into, such as a smile or a squashed ball. It has the same vertices
///     in other places. In the .glb file, it's a morph target.
/// </summary>
public sealed class ShapeKey
{
    internal ShapeKey(
        MeshObject owner,
        string name,
        IEnumerable<Vector3> vertices)
    {
        Owner = owner;
        Name = name;
        Vertices = [.. vertices];
    }

    /// <summary>
    ///     Gets the shape key's name, unique in its object.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the positions of the vertices in this shape, in the order of <see cref="Mesh.Vertices" />.
    /// </summary>
    public IList<Vector3> Vertices { get; }

    /// <summary>
    ///     Gets or sets how much of this shape the object has when no animation changes it, from 0, the mesh's own shape, to 1. The changes
    ///     of several shape keys add up.
    /// </summary>
    public float Value { get; set; }

    internal MeshObject Owner { get; }
}
