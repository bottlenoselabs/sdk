// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Fireworks;

[With<Rocket>]
internal partial struct DrawRocketsSystem : ISystem
{
    private static readonly Vector2 Size = new(3, 14);
    private static readonly Vector4 HeadColor = new(1, 0.85f, 0.6f, 1);
    private static readonly Vector4 TrailEndColor = new(0, 0, 0, 1);

    public Quads Quads;

    public void Execute(in Position position)
    {
        var topLeft = position.Value - new Vector2(Size.X / 2);
        Quads.Add(topLeft, Size, HeadColor, TrailEndColor);
    }
}
