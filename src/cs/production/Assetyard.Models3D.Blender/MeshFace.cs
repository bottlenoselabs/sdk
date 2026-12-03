// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Models3D.Blender;

/// <summary>
///     A face of a <see cref="Mesh" />, with three or more vertices.
/// </summary>
/// <param name="Vertices">The indices of the face's vertices, counterclockwise seen from its front.</param>
/// <param name="Material">The index of the face's material in its object's materials.</param>
public sealed record MeshFace(IReadOnlyList<int> Vertices, int Material = 0);
