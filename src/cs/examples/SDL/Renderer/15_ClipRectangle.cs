// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/renderer/15-cliprect of SDL: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

/// <summary>
///     Draws an image over the whole window, but only the part in a square that moves around is visible.
/// </summary>
internal sealed class ClipRectangle(Game game) : RendererExample(game)
{
    private const int Size = 250;

    // In pixels per second
    private const float Speed = 200;

    private Texture? _texture;
    private Vector2 _position;
    private Vector2 _direction = Vector2.One;

    public override bool TryStart()
    {
        return TryLoadTexture("Images/sample.png", out _texture);
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        _position += _direction * Speed * (float)deltaTime.TotalSeconds;

        // It turns around when it has left the window
        (_position.X, _direction.X) = TurnAround(_position.X, _direction.X, Width);
        (_position.Y, _direction.Y) = TurnAround(_position.Y, _direction.Y, Height);
    }

    public override void OnDraw()
    {
        Renderer.ClipRectangle = new Rectangle((int)MathF.Round(_position.X), (int)MathF.Round(_position.Y), Size, Size);

        // This ignores the clip rectangle
        Renderer.DrawColor = new Rgba8U(33, 33, 33, 255);
        Renderer.Clear();

        Renderer.RenderTexture(_texture!);
        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }

    private static (float Position, float Direction) TurnAround(
        float position,
        float direction,
        int windowSize)
    {
        if (position < -Size)
        {
            return (-Size, 1);
        }

        return position >= windowSize ? (windowSize - 1, -1) : (position, direction);
    }
}
