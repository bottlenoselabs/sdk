// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Modeling.Blender;

/// <summary>
///     How a surface looks: a flat color, and how it reflects light.
/// </summary>
/// <param name="name">The material's name, unique in its model.</param>
/// <param name="color">The color as linear red, green and blue, from 0 to 1.</param>
public sealed class Material(string name, Vector3 color)
{
    /// <summary>
    ///     Gets the material's name, unique in its model.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    ///     Gets or sets the color as linear red, green and blue, from 0 to 1.
    /// </summary>
    public Vector3 Color { get; set; } = color;

    /// <summary>
    ///     Gets or sets how rough the surface is, from 0, a mirror, to 1.
    /// </summary>
    public float Roughness { get; set; } = 0.8f;

    /// <summary>
    ///     Gets or sets how metallic the surface is: 0 for anything else, 1 for metal.
    /// </summary>
    public float Metallic { get; set; }
}
