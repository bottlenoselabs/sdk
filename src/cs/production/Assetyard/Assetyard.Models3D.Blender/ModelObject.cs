// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text.Json;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

public abstract class ModelObject
{
    private protected ModelObject(Model model, string name)
    {
        Model = model;
        Name = name;
    }

    public string Name { get; }

    public Vector3 Position { get; set; }

    public Quaternion Rotation { get; set; } = Quaternion.Identity;

    public Vector3 Scale { get; set; } = Vector3.One;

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
