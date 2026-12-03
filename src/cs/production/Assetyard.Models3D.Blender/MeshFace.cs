// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

/// <summary>
///     A face of a <see cref="Mesh" />, with three or more vertices.
/// </summary>
/// <param name="Vertices">The indices of the face's vertices, counterclockwise seen from its front.</param>
/// <param name="Material">The index of the face's material in its object's materials.</param>
/// <param name="TexCoords">
///     Where each of the vertices is in the material's texture, as in Blender: from (0, 0) at the bottom left to (1, 1) at the top right.
///     The texture repeats outside of that. <c>null</c> for a face without a texture.
/// </param>
/// <param name="Colors">
///     The color at each of the vertices, as linear red, green and blue from 0 to 1, which blend across the face. They're multiplied with
///     the material's color and texture. <c>null</c> for white, which changes nothing.
/// </param>
public sealed record MeshFace(
    IReadOnlyList<int> Vertices,
    int Material = 0,
    IReadOnlyList<Vector2>? TexCoords = null,
    IReadOnlyList<Vector3>? Colors = null);
