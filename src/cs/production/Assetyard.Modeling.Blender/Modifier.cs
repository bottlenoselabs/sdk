// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json;

namespace bottlenoselabs.Assetyard.Modeling.Blender;

/// <summary>
///     One of Blender's modifiers: changes an object's mesh when the model is cooked, such as beveling its edges.
/// </summary>
public abstract class Modifier
{
    private protected Modifier()
    {
    }

    /// <summary>
    ///     Gets Blender's identifier for this kind of modifier, such as <c>BEVEL</c>.
    /// </summary>
    internal abstract string BlenderType { get; }

    /// <summary>
    ///     Writes the modifier as JSON, which Assetyard's <c>modifiers.py</c> reads inside Blender. Objects it refers to must be in
    ///     <paramref name="model" />.
    /// </summary>
    internal void Write(Utf8JsonWriter json, Model model)
    {
        json.WriteStartObject();
        json.WriteString("type", BlenderType);
        json.WriteStartObject("settings");
        WriteSettings(new SettingsWriter(json, model));
        json.WriteEndObject();
        json.WriteEndObject();
    }

    /// <summary>
    ///     Writes the settings that are set, in Blender's order.
    /// </summary>
    internal abstract void WriteSettings(SettingsWriter writer);
}
