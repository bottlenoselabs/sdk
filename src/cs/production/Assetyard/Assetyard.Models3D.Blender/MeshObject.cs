// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text.Json;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

/// <summary>
///     An object with a surface.
/// </summary>
public sealed class MeshObject : ModelObject
{
    private readonly Dictionary<string, VertexGroup> _vertexGroups = [];
    private readonly List<ShapeKey> _shapeKeys = [];

    internal MeshObject(
        Model model,
        string name,
        Mesh mesh,
        IEnumerable<Material> materials)
        : base(model, name)
    {
        Mesh = mesh;
        Materials = [.. materials];
    }

    /// <summary>
    ///     Gets the mesh, before its modifiers change it.
    /// </summary>
    public Mesh Mesh { get; }

    /// <summary>
    ///     Gets the materials. Each face has the index of one of them.
    /// </summary>
    public IReadOnlyList<Material> Materials { get; }

    /// <summary>
    ///     Gets the modifiers, which change the mesh in this order when the model is cooked.
    /// </summary>
    public IList<Modifier> Modifiers { get; } = new List<Modifier>();

    /// <summary>
    ///     Gets the other shapes that the object can change into.
    /// </summary>
    public IReadOnlyList<ShapeKey> ShapeKeys => _shapeKeys;

    /// <summary>
    ///     Gets or sets whether the object is in the .glb file. Turn it off for an object that only modifiers use, such as one that's cut
    ///     out of another with a <see cref="BooleanModifier" />.
    /// </summary>
    public bool IsExported { get; set; } = true;

    /// <summary>
    ///     Gets or sets the skeleton that moves the mesh, with the weights of <see cref="SetBoneWeight" />. It's also the parent.
    /// </summary>
    public SkeletonObject? Skeleton { get; set; }

    /// <summary>
    ///     Adds another shape that the object can change into: see <see cref="ShapeKey.Value" /> and <see cref="Animation.SetShapeKey" />.
    ///     Add it after the mesh has all its vertices.
    /// </summary>
    /// <param name="name">The shape key's name, unique in the object.</param>
    /// <param name="getPosition">Gets where a vertex is in the new shape from where it is in the mesh.</param>
    /// <remarks>
    ///     <para>
    ///         Modifiers are applied to each shape. They have to make the same faces for all of them, which those that depend on where the
    ///         vertices are, such as <see cref="BooleanModifier" />, may not do: cooking the model then fails.
    ///     </para>
    /// </remarks>
    public ShapeKey AddShapeKey(string name, Func<Vector3, Vector3> getPosition)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(getPosition);
        if (_shapeKeys.Any(existing => existing.Name == name))
        {
            throw new ArgumentException($"{Name} already has a shape key named {name}", nameof(name));
        }

        var result = new ShapeKey(this, name, Mesh.Vertices.Select(getPosition));
        _shapeKeys.Add(result);
        return result;
    }

    /// <summary>
    ///     Adds a vertex group, or gets the one that has the name.
    /// </summary>
    public VertexGroup GetVertexGroup(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (!_vertexGroups.TryGetValue(name, out var group))
        {
            group = new VertexGroup(this, name);
            _vertexGroups.Add(name, group);
        }

        return group;
    }

    /// <summary>
    ///     Sets how much a bone of <see cref="Skeleton" /> moves a vertex, from 0 to 1. The weights of a vertex usually add up to 1.
    /// </summary>
    public void SetBoneWeight(
        Bone bone,
        int vertex,
        float weight)
    {
        ArgumentNullException.ThrowIfNull(bone);
        if (bone.Skeleton != Skeleton)
        {
            throw new ArgumentException($"{bone.Name} isn't a bone of the skeleton of {Name}; set {nameof(Skeleton)} first", nameof(bone));
        }

        GetVertexGroup(bone.Name).SetWeight(vertex, weight);
    }

    private protected override void WriteContent(Utf8JsonWriter json)
    {
        if (Skeleton != null && Parent != null)
        {
            throw new InvalidOperationException($"{Name} has a skeleton, which is also its parent, so it can't have another parent");
        }

        Mesh.Write(json, Name, Materials.Count);
        json.WriteBoolean("exported", IsExported);
        json.WriteString("skeleton", Skeleton?.Name);
        json.WriteStartArray("materials");
        foreach (var material in Materials)
        {
            json.WriteStringValue(material.Name);
        }

        json.WriteEndArray();
        json.WriteStartArray("vertex_groups");
        foreach (var group in _vertexGroups.Values)
        {
            json.WriteStartObject();
            json.WriteString("name", group.Name);
            json.WriteStartArray("weights");
            foreach (var (vertex, weight) in group.Weights)
            {
                json.WriteStartArray();
                json.WriteNumberValue(vertex);
                json.WriteNumberValue(weight);
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteStartArray("modifiers");
        foreach (var modifier in Modifiers)
        {
            modifier.Write(json, Model);
        }

        json.WriteEndArray();
        WriteShapeKeys(json);
    }

    private void WriteShapeKeys(Utf8JsonWriter json)
    {
        json.WriteStartArray("shape_keys");
        foreach (var shapeKey in _shapeKeys)
        {
            if (shapeKey.Vertices.Count != Mesh.Vertices.Count)
            {
                throw new InvalidOperationException(
                    $"The shape key {shapeKey.Name} of {Name} has {shapeKey.Vertices.Count} vertices, but the mesh has {Mesh.Vertices.Count}");
            }

            if (shapeKey.Value is not (>= 0 and <= 1))
            {
                throw new InvalidOperationException($"The value of the shape key {shapeKey.Name} of {Name} isn't from 0 to 1: {shapeKey.Value}");
            }

            json.WriteStartObject();
            json.WriteString("name", shapeKey.Name);
            json.WriteNumber("value", shapeKey.Value);
            json.WriteStartArray("vertices");
            foreach (var vertex in shapeKey.Vertices)
            {
                if (!float.IsFinite(vertex.X + vertex.Y + vertex.Z))
                {
                    throw new InvalidOperationException($"The shape key {shapeKey.Name} of {Name} has a vertex at {vertex}");
                }

                json.WriteVector(vertex);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }
}
