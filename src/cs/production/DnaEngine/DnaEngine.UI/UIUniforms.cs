// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;

namespace bottlenoselabs.DnaEngine.UI;

/// <summary>
///     Where a panel's boxes are drawn: from the panel's units to clip space.
/// </summary>
/// <param name="Transform">The panel's transform, then the camera's view and projection.</param>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct UIVertexUniforms(Matrix4x4 Transform);
