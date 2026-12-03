// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text.Json;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

/// <summary>
///     Writes a modifier's settings as JSON properties, leaving out those that are null, so they keep Blender's value.
/// </summary>
internal readonly struct SettingsWriter(Utf8JsonWriter json, Model model)
{
    public void Write(string name, bool? value)
    {
        if (value.HasValue)
        {
            json.WriteBoolean(name, value.Value);
        }
    }

    public void Write(string name, int? value)
    {
        if (value.HasValue)
        {
            json.WriteNumber(name, value.Value);
        }
    }

    public void Write(string name, float? value)
    {
        if (value.HasValue)
        {
            json.WriteNumber(name, value.Value);
        }
    }

    public void Write(string name, string? value)
    {
        if (value != null)
        {
            json.WriteString(name, value);
        }
    }

    public void Write(string name, Vector2? value)
    {
        if (value.HasValue)
        {
            WriteArray(name, [value.Value.X, value.Value.Y]);
        }
    }

    public void Write(string name, Vector3? value)
    {
        if (value.HasValue)
        {
            WriteArray(name, [value.Value.X, value.Value.Y, value.Value.Z]);
        }
    }

    public void Write(string name, Axes? value)
    {
        if (value.HasValue)
        {
            json.WriteStartArray(name);
            json.WriteBooleanValue((value.Value & Axes.X) != 0);
            json.WriteBooleanValue((value.Value & Axes.Y) != 0);
            json.WriteBooleanValue((value.Value & Axes.Z) != 0);
            json.WriteEndArray();
        }
    }

    // An enum with flags: the names of those that are set
    public void Write(string name, IReadOnlyList<string>? value)
    {
        if (value != null)
        {
            json.WriteStartArray(name);
            foreach (var item in value)
            {
                json.WriteStringValue(item);
            }

            json.WriteEndArray();
        }
    }

    public void Write(string name, ModelObject? value)
    {
        if (value != null)
        {
            if (value.Model != model)
            {
                throw new InvalidOperationException($"A modifier refers to {value.Name}, which is in another model");
            }

            json.WriteStartObject(name);
            json.WriteString("object", value.Name);
            json.WriteEndObject();
        }
    }

    private void WriteArray(string name, ReadOnlySpan<float> values)
    {
        json.WriteStartArray(name);
        foreach (var value in values)
        {
            json.WriteNumberValue(value);
        }

        json.WriteEndArray();
    }
}
