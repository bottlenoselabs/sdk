// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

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

    public string Name { get; }

    public IList<Vector3> Vertices { get; }

    public float Value { get; set; }

    internal MeshObject Owner { get; }
}
