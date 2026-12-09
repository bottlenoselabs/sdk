// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

internal readonly record struct ComputeTextureUniforms(Vector2 Size)
{
    public const int ThreadsX = 8;

    public const int ThreadsY = 4;

    public const int Width = 20;

    public const int Height = 6;

    public static ComputeTextureUniforms Create()
    {
        return new ComputeTextureUniforms(new Vector2(Width, Height));
    }

    public static Vector4[] CreateTints()
    {
        return [.. Enumerable.Range(0, Height).Select(row => new Vector4(row * 0.2f, 1 - (row * 0.1f), 0.5f, 1))];
    }
}
