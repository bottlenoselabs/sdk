// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Fireworks;

internal partial struct DrawSparksSystem : ISystem
{
    private const float Size = 3;
    private const float FlashSeconds = 0.2f;

    public Quads Quads;
    public ReadOnlyComponents<Burst> Bursts;

    public void Execute(in Position position, in Parent parent)
    {
        ref readonly var burst = ref Bursts.Get(parent.Value);
        var flash = MathF.Max(0, 1 - (burst.Age / FlashSeconds));
        var color = Vector3.Lerp(burst.Color, Vector3.One, flash);
        var lifeLeft = 1 - (burst.Age / burst.Duration);
        var brightness = lifeLeft * lifeLeft;
        var topLeft = position.Value - new Vector2(Size / 2);
        Quads.Add(topLeft, new Vector2(Size), new Vector4(color * brightness, 1));
    }
}
