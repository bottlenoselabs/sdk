// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     What Compute.shader.cs is given.
/// </summary>
internal readonly record struct ComputeUniforms(
    Matrix4x4 Transform,
    Vector3 Tint,
    uint ItemCount)
{
    /// <summary>
    ///     How many threads are in a group.
    /// </summary>
    public const int ThreadsPerGroup = 3;

    /// <summary>
    ///     Gets the ones that the game uses.
    /// </summary>
    public static ComputeUniforms Create()
    {
        var transform = new Matrix4x4(
            0.9f, 0.1f, 0, 0,
            0, 0.8f, 0.2f, 0,
            0.1f, 0, 0.7f, 0.1f,
            0, 0.1f, 0, 0.9f);
        return new ComputeUniforms(transform, new Vector3(0.9f, 0.7f, 0.5f), 4);
    }
}
