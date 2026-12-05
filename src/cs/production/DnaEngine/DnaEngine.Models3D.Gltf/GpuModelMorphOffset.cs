// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     How far morph targets move a vertex, as the vertex shader reads it, 24 bytes: to add to its position and its normal.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct GpuModelMorphOffset(Vector3 Position, Vector3 Normal);
