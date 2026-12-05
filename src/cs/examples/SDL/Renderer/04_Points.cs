// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/renderer/04-points of SDL: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Renderer;

/// <summary>
///     Moves many points, and draws them all at once, which is faster than one at a time.
/// </summary>
internal sealed class Points(Game game) : RendererExample(game)
{
    // In pixels per second
    private const float MinSpeed = 30;
    private const float MaxSpeed = 60;

    // Two arrays instead of one, because the renderer takes only the positions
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
            // To the right and down
            _positions[i] += new Vector2(_speeds[i] * (float)deltaTime.TotalSeconds);
            if (_positions[i].X >= Width || _positions[i].Y >= Height)
            {
                // It left the window, so it starts again at the top or the left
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
