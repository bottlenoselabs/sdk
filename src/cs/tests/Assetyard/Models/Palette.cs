// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Modeling.Blender;

/// <summary>
///     Colors that the model scripts share, with #:include.
/// </summary>
internal static class Palette
{
    public static Material Wood { get; } = new("Wood", new Vector3(0.45f, 0.26f, 0.12f));

    public static Material Plaster { get; } = new("Plaster", new Vector3(0.85f, 0.8f, 0.7f));

    public static Material Tiles { get; } = new("Tiles", new Vector3(0.5f, 0.15f, 0.1f));

    public static Material Grass { get; } = new("Grass", new Vector3(0.2f, 0.4f, 0.12f));

    public static Material Bark { get; } = new("Bark", new Vector3(0.25f, 0.15f, 0.08f));

    public static Material Leaves { get; } = new("Leaves", new Vector3(0.15f, 0.4f, 0.1f));

    public static Material Skin { get; } = new("Skin", new Vector3(0.8f, 0.4f, 0.4f)) { Roughness = 0.4f };
}
