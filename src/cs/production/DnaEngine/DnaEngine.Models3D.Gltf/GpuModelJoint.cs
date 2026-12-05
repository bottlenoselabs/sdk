// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     A joint as the vertex shader reads it, 48 bytes: the rows of a 3 by 4 matrix to multiply with a position as a column.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct GpuModelJoint(
    Vector4 X,
    Vector4 Y,
    Vector4 Z)
{
    public GpuModelJoint(in Matrix4x4 m)
        : this(new Vector4(m.M11, m.M21, m.M31, m.M41), new Vector4(m.M12, m.M22, m.M32, m.M42), new Vector4(m.M13, m.M23, m.M33, m.M43))
    {
    }
}
