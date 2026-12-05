// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     Four numbers from 0 to 65535, for <see cref="GpuModelVertex.Joints" /> and <see cref="GpuModelVertex.Weights" />.
/// </summary>
/// <param name="X">The first number.</param>
/// <param name="Y">The second number.</param>
/// <param name="Z">The third number.</param>
/// <param name="W">The fourth number.</param>
[PublicAPI]
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UShort4(
    ushort X,
    ushort Y,
    ushort Z,
    ushort W);
