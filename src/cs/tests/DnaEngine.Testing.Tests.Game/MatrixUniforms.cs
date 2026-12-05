// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     What Matrices.shader.cs is given, in both of its stages. The matrices are different from their transposes, and from each other.
/// </summary>
internal readonly record struct MatrixUniforms(
    Matrix4x4 First,
    Matrix4x4 Second,
    Vector4 Vector)
{
    /// <summary>
    ///     Gets the ones that the game uses. Results are from -1 to 1, to be colors.
    /// </summary>
    public static MatrixUniforms Create()
    {
        var first = new Matrix4x4(
            0.31f, -0.22f, 0.13f, 0.04f,
            0.05f, 0.36f, -0.27f, 0.18f,
            -0.29f, 0.11f, 0.32f, -0.23f,
            0.24f, -0.15f, 0.06f, 0.37f);
        var second = new Matrix4x4(
            -0.17f, 0.28f, 0.09f, 0.35f,
            0.26f, 0.07f, 0.38f, -0.19f,
            0.12f, -0.33f, 0.14f, 0.25f,
            0.34f, 0.16f, -0.21f, 0.03f);
        return new MatrixUniforms(first, second, new Vector4(0.9f, -0.6f, 0.4f, 0.7f));
    }
}
