// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Fireworks;

internal partial struct DrawLaunchersSystem : ISystem
{
    private static readonly Vector2 Size = new(10, 12);
    private static readonly Vector4 Color = new(0.2f, 0.19f, 0.26f, 1);

    public Quads Quads;

    public void Execute(in Launcher launcher)
    {
        var topLeft = new Vector2(launcher.X - (Size.X / 2), Sky.GroundY - Size.Y);
        Quads.Add(topLeft, Size, Color);
    }
}
