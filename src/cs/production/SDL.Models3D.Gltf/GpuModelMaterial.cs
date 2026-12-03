// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL.Models3D.Gltf;

/// <summary>
///     How a <see cref="GpuModelPart" /> looks, for the game's shader to use.
/// </summary>
/// <param name="Name">The material's name, such as in Blender; empty when the part has no material.</param>
/// <param name="BaseColor">The color and opacity. Linear, not sRGB.</param>
/// <param name="Metallic">How metallic the surface is, from 0 to 1.</param>
/// <param name="Roughness">How rough the surface is, from 0, a mirror, to 1.</param>
/// <param name="Emissive">The light the surface gives off by itself. Linear, not sRGB.</param>
/// <param name="IsDoubleSided">Whether the back of the faces is visible too.</param>
[PublicAPI]
public sealed record GpuModelMaterial(
    string Name,
    Rgba32F BaseColor,
    float Metallic,
    float Roughness,
    Vector3 Emissive,
    bool IsDoubleSided);
