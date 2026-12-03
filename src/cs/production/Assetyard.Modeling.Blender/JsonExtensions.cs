// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text.Json;

namespace bottlenoselabs.Assetyard.Modeling.Blender;

/// <summary>
///     Writes vectors and rotations as JSON arrays.
/// </summary>
internal static class JsonExtensions
{
    public static void WriteVector(this Utf8JsonWriter json, Vector3 value)
    {
        json.WriteStartArray();
        json.WriteNumberValue(value.X);
        json.WriteNumberValue(value.Y);
        json.WriteNumberValue(value.Z);
        json.WriteEndArray();
    }

    // In Blender's order: W first
    public static void WriteRotation(this Utf8JsonWriter json, Quaternion value)
    {
        json.WriteStartArray();
        json.WriteNumberValue(value.W);
        json.WriteNumberValue(value.X);
        json.WriteNumberValue(value.Y);
        json.WriteNumberValue(value.Z);
        json.WriteEndArray();
    }
}
