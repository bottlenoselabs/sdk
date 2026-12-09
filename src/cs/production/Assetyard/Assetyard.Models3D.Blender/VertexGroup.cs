// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Models3D.Blender;

public sealed class VertexGroup
{
    private readonly MeshObject _owner;

    internal VertexGroup(MeshObject owner, string name)
    {
        _owner = owner;
        Name = name;
    }

    public string Name { get; }

    internal SortedDictionary<int, float> Weights { get; } = [];

    public void SetWeight(int vertex, float weight)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(vertex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(vertex, _owner.Mesh.Vertices.Count);
        if (weight is not (>= 0 and <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(weight), weight, "A weight is from 0 to 1");
        }

        Weights[vertex] = weight;
    }
}
