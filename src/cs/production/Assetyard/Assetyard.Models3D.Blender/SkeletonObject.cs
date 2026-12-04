// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text.Json;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

/// <summary>
///     Bones that move the meshes that have this as their <see cref="MeshObject.Skeleton" />: Blender's armature.
/// </summary>
public sealed class SkeletonObject : ModelObject
{
    private readonly List<Bone> _bones = [];

    internal SkeletonObject(Model model, string name)
        : base(model, name)
    {
    }

    /// <summary>
    ///     Gets the bones.
    /// </summary>
    public IReadOnlyList<Bone> Bones => _bones;

    /// <summary>
    ///     Adds a bone.
    /// </summary>
    /// <param name="name">The bone's name, unique in the skeleton.</param>
    /// <param name="head">Where the bone starts, and turns around, relative to the skeleton.</param>
    /// <param name="tail">Where the bone ends, relative to the skeleton.</param>
    /// <param name="parent">The bone that this one moves with.</param>
    public Bone AddBone(
        string name,
        Vector3 head,
        Vector3 tail,
        Bone? parent = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (_bones.Any(bone => bone.Name == name))
        {
            throw new ArgumentException($"{Name} already has a bone named {name}", nameof(name));
        }

        if (parent != null && parent.Skeleton != this)
        {
            throw new ArgumentException($"{parent.Name} isn't a bone of {Name}", nameof(parent));
        }

        // Blender removes bones without a length
        if (Vector3.Distance(head, tail) < 0.0001f)
        {
            throw new ArgumentException($"The bone {name} has no length", nameof(tail));
        }

        var bone = new Bone(this, name, head, tail, parent);
        _bones.Add(bone);
        return bone;
    }

    private protected override void WriteContent(Utf8JsonWriter json)
    {
        if (_bones.Count == 0)
        {
            throw new InvalidOperationException($"The skeleton {Name} has no bones");
        }

        json.WriteStartArray("bones");
        foreach (var bone in _bones)
        {
            json.WriteStartObject();
            json.WriteString("name", bone.Name);
            json.WritePropertyName("head");
            json.WriteVector(bone.Head);
            json.WritePropertyName("tail");
            json.WriteVector(bone.Tail);
            json.WriteString("parent", bone.Parent?.Name);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }
}
