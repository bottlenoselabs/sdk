// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Renderer;

internal sealed class Points(Game game) : RendererExample(game)
{
    private const float MinSpeed = 30;
    private const float MaxSpeed = 60;

    private readonly Vector2[] _positions = new Vector2[500];
    private readonly float[] _speeds = new float[500];

    public override bool TryStart()
    {
        for (var i = 0; i < _positions.Length; i++)
        {
            _positions[i] = new Vector2(SDL_randf() * Width, SDL_randf() * Height);
            _speeds[i] = GetRandomSpeed();
        }

        return true;
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        for (var i = 0; i < _positions.Length; i++)
        {
            _positions[i] += new Vector2(_speeds[i] * (float)deltaTime.TotalSeconds);
            if (_positions[i].X >= Width || _positions[i].Y >= Height)
            {
                _positions[i] = SDL_rand(2) == 1 ? new Vector2(SDL_randf() * Width, 0) : new Vector2(0, SDL_randf() * Height);
                _speeds[i] = GetRandomSpeed();
            }
        }
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();
        Renderer.DrawColor = Rgba8U.White;
        Renderer.RenderPoints(_positions);
        Renderer.Present();
    }

    private static float GetRandomSpeed()
    {
        return MinSpeed + (SDL_randf() * (MaxSpeed - MinSpeed));
    }
}
