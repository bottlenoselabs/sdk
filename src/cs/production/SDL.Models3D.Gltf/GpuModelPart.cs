// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL.Models3D.Gltf;

/// <summary>
///     A part of a <see cref="GpuModel" /> that's drawn at once: the faces of one object that have the same material.
/// </summary>
/// <param name="Name">The object's name, such as in Blender. An object with several materials has several parts.</param>
/// <param name="Material">How the part looks.</param>
/// <param name="Transform">Where the part is in the model at rest, for drawing it without a <see cref="GpuModelPose" />.</param>
/// <param name="FirstIndex">The first of the part's indices in <see cref="GpuModel.IndexBuffer" />.</param>
/// <param name="IndexCount">The number of indices: three for each triangle.</param>
/// <param name="FirstJoint">
///     The first of the part's joints in a <see cref="GpuModelPose" />, for the vertex shader to add to <see cref="GpuModelVertex.Joints" />.
/// </param>
[PublicAPI]
public sealed record GpuModelPart(string Name, GpuModelMaterial Material, Matrix4x4 Transform, int FirstIndex, int IndexCount, int FirstJoint);
