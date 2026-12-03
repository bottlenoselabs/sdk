// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

/// <summary>
///     An object with a surface.
/// </summary>
public sealed class MeshObject : ModelObject
{
    private readonly Dictionary<string, VertexGroup> _vertexGroups = [];

    internal MeshObject(Model model, string name, Mesh mesh, IEnumerable<Material> materials)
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
    ///     Gets or sets whether the object is in the .glb file. Turn it off for an object that only modifiers use, such as one that's cut
    ///     out of another with a <see cref="BooleanModifier" />.
    /// </summary>
    public bool IsExported { get; set; } = true;

    /// <summary>
    ///     Gets or sets the skeleton that moves the mesh, with the weights of <see cref="SetBoneWeight" />. It's also the parent.
    /// </summary>
    public SkeletonObject? Skeleton { get; set; }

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
    public void SetBoneWeight(Bone bone, int vertex, float weight)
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
    }
}
