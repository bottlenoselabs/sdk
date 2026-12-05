// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/pen/01-drawing-lines of SDL: see README.md
using System.Globalization;
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Pen;

/// <summary>
///     Draws lines with a pen, which are darker when it's pressed harder. With more than one pen, they're treated as one here.
/// </summary>
internal sealed class DrawingLines(Game game) : RendererExample(game)
{
    // The lines are drawn into this only once, instead of all of them in each frame
    private Texture? _drawing;
    private float _pressure;
    private Vector2? _previousPosition;
    private Vector2 _tilt;

    public override bool TryStart()
    {
        _drawing = Renderer.CreateTexture(Width, Height, TextureAccess.Target);
        Renderer.RenderTarget = _drawing;
        Renderer.DrawColor = new Rgba8U(100, 100, 100, 255);
        Renderer.Clear();
        Renderer.RenderTarget = null;
        return true;
    }

    public override void OnPenMove(in PenMoveEvent e)
    {
        if (_pressure == 0)
        {
            // It's above the surface
            _previousPosition = null;
            return;
        }

        var position = Renderer.GetPositionFromWindow(e.Position);
        if (_previousPosition is { } previousPosition)
        {
            // See-through when it's pressed lightly
            Renderer.RenderTarget = _drawing;
            Renderer.DrawBlendMode = BlendMode.Alpha;
            Renderer.DrawColorF = new Rgba32F(0, 0, 0, _pressure);
            Renderer.RenderLine(previousPosition.X, previousPosition.Y, position.X, position.Y);
            Renderer.RenderTarget = null;
        }

        _previousPosition = position;
    }

    public override void OnPenAxisChanged(in PenAxisEvent e)
    {
        switch (e.Axis)
        {
            case PenAxis.Pressure:
                _pressure = e.Value;
                break;
            case PenAxis.TiltX:
                _tilt.X = e.Value;
                break;
            case PenAxis.TiltY:
                _tilt.Y = e.Value;
                break;
        }
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();
        Renderer.RenderTexture(_drawing!);
        Renderer.RenderDebugText(string.Create(CultureInfo.InvariantCulture, $"Tilt: {_tilt.X:0.000000} {_tilt.Y:0.000000}"), 0, 8);
        Renderer.Present();
    }

    public override void OnStop()
    {
        _drawing?.Dispose();
    }
}
