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
