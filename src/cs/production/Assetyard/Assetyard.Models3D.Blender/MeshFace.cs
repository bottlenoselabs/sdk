// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

public sealed record MeshFace(
    IReadOnlyList<int> Vertices,
    int Material = 0,
    IReadOnlyList<Vector2>? TexCoords = null,
    IReadOnlyList<Vector3>? Colors = null);
