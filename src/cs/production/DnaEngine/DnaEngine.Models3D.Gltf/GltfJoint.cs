// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     Moves vertices with a node: with a bone, or, for objects without bones, with the object itself.
/// </summary>
/// <param name="Node">The node's index.</param>
/// <param name="InverseBind">From the vertices' positions to the node.</param>
internal readonly record struct GltfJoint(int Node, Matrix4x4 InverseBind);
