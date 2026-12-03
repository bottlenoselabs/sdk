// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Modeling.Blender;

/// <summary>
///     Some of an object's vertices, each with a weight from 0 to 1. Modifiers can be limited to one by its name, and a bone moves the
///     vertices of the group with its name.
/// </summary>
public sealed class VertexGroup
{
    private readonly MeshObject _owner;

    internal VertexGroup(MeshObject owner, string name)
    {
        _owner = owner;
        Name = name;
    }

    /// <summary>
    ///     Gets the group's name, unique in its object.
    /// </summary>
    public string Name { get; }

    internal SortedDictionary<int, float> Weights { get; } = [];

    /// <summary>
    ///     Sets the weight of a vertex.
    /// </summary>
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
