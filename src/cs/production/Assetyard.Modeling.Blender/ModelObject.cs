// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text.Json;

namespace bottlenoselabs.Assetyard.Modeling.Blender;

/// <summary>
///     An object in a <see cref="Model" />: a <see cref="MeshObject" /> or a <see cref="SkeletonObject" />.
/// </summary>
public abstract class ModelObject
{
    private protected ModelObject(Model model, string name)
    {
        Model = model;
        Name = name;
    }

    /// <summary>
    ///     Gets the object's name, unique in its model. It's the name of its node in the .glb file.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets or sets the position, relative to the parent. Z is up.
    /// </summary>
    public Vector3 Position { get; set; }

    /// <summary>
    ///     Gets or sets the rotation, relative to the parent.
    /// </summary>
    public Quaternion Rotation { get; set; } = Quaternion.Identity;

    /// <summary>
    ///     Gets or sets the scale, relative to the parent.
    /// </summary>
    public Vector3 Scale { get; set; } = Vector3.One;

    /// <summary>
    ///     Gets or sets the object that this one moves with.
    /// </summary>
    public ModelObject? Parent { get; set; }

    internal Model Model { get; }

    internal void Write(Utf8JsonWriter json)
    {
        json.WriteStartObject();
        json.WriteString("name", Name);
        json.WritePropertyName("position");
        json.WriteVector(Position);
        json.WritePropertyName("rotation");
        json.WriteRotation(Rotation);
        json.WritePropertyName("scale");
        json.WriteVector(Scale);
        json.WriteString("parent", Parent?.Name);
        WriteContent(json);
        json.WriteEndObject();
    }

    private protected abstract void WriteContent(Utf8JsonWriter json);
}
