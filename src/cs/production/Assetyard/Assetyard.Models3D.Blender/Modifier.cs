// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

public abstract class Modifier
{
    private protected Modifier()
    {
    }

    internal abstract string BlenderType { get; }

    internal void Write(Utf8JsonWriter json, Model model)
    {
        json.WriteStartObject();
        json.WriteString("type", BlenderType);
        json.WriteStartObject("settings");
        WriteSettings(new SettingsWriter(json, model));
        json.WriteEndObject();
        json.WriteEndObject();
    }

    internal abstract void WriteSettings(SettingsWriter writer);
}
