// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     What ComputeTextures.shader.cs is given.
/// </summary>
internal readonly record struct ComputeTextureUniforms(Vector2 Size)
{
    /// <summary>
    ///     How many columns of threads are in a group.
    /// </summary>
    public const int ThreadsX = 8;

    /// <summary>
    ///     How many rows of threads are in a group.
    /// </summary>
    public const int ThreadsY = 4;

    /// <summary>
    ///     The width of the textures that the shader writes.
    /// </summary>
    public const int Width = 20;

    /// <summary>
    ///     The height of the textures that the shader writes.
    /// </summary>
    public const int Height = 6;

    /// <summary>
    ///     Gets the ones that the game uses.
    /// </summary>
    public static ComputeTextureUniforms Create()
    {
        return new ComputeTextureUniforms(new Vector2(Width, Height));
    }

    /// <summary>
    ///     Gets the first colors that the shader is given: one for each row of the textures that it writes.
    /// </summary>
    public static Vector4[] CreateTints()
    {
        return [.. Enumerable.Range(0, Height).Select(row => new Vector4(row * 0.2f, 1 - (row * 0.1f), 0.5f, 1))];
    }
}
