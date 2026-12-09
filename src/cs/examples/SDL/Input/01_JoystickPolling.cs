// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Input;

internal sealed class JoystickPolling(Game game) : RendererExample(game)
{
    private const float PartSize = 30;

    private readonly Rgba8U[] _colors = new Rgba8U[64];

    private Size WindowSize => Game.Window.Size;

    public override bool TryStart()
    {
        Renderer.SetLogicalSize(0, 0, LogicalPresentation.Disabled);
        for (var i = 0; i < _colors.Length; i++)
        {
            _colors[i] = new Rgba8U((byte)SDL_rand(255), (byte)SDL_rand(255), (byte)SDL_rand(255), 255);
        }

        return true;
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();

        var joystick = Game.Joysticks.Count == 0 ? null : Game.Joysticks[0];
        if (joystick != null)
        {
            DrawAxes(joystick);
            DrawButtons(joystick);
            DrawHats(joystick);
        }

        Renderer.DrawColor = Rgba8U.White;
        var text = joystick?.Name ?? "Plug in a joystick, please.";
        DrawCenteredText(text, WindowSize.Width / 2f, (WindowSize.Height - Renderer2D.DebugTextCharacterSize) / 2f);
        Renderer.Present();
    }

    private void DrawAxes(Joystick joystick)
    {
        var y = (WindowSize.Height - (joystick.AxesCount * PartSize)) / 2;
        var center = WindowSize.Width / 2f;
        for (var i = 0; i < joystick.AxesCount; i++)
        {
            var end = center + (joystick.GetAxis(i) * center);
            Renderer.DrawColor = _colors[i % _colors.Length];
            Renderer.RenderRectangleFill(new RectangleF(MathF.Min(center, end), y, MathF.Abs(end - center), PartSize));
            y += PartSize;
        }
    }

    private void DrawButtons(Joystick joystick)
    {
        var x = (WindowSize.Width - (joystick.ButtonsCount * PartSize)) / 2;
        for (var i = 0; i < joystick.ButtonsCount; i++)
        {
            var square = new RectangleF(x, 0, PartSize, PartSize);
            Renderer.DrawColor = joystick.IsButtonDown(i) ? _colors[i % _colors.Length] : Rgba8U.Black;
            Renderer.RenderRectangleFill(square);
            Renderer.DrawColor = Rgba8U.White;
            Renderer.RenderRectangle(square);
            x += PartSize;
        }
    }

    private void DrawHats(Joystick joystick)
    {
        const float Part = PartSize / 3;
        var y = WindowSize.Height - PartSize;
        var x = ((WindowSize.Width - (joystick.HatsCount * PartSize * 2)) / 2) + (PartSize / 2);
        for (var i = 0; i < joystick.HatsCount; i++)
        {
            Renderer.DrawColor = new Rgba8U(90, 90, 90, 255);
            Renderer.RenderRectangleFill(new RectangleF(x, y + Part, PartSize, Part));
            Renderer.RenderRectangleFill(new RectangleF(x + Part, y, Part, PartSize));

            Renderer.DrawColor = _colors[i % _colors.Length];
            var hat = joystick.GetHat(i);
            if (hat.HasFlag(JoystickHat.Up))
            {
                Renderer.RenderRectangleFill(new RectangleF(x + Part, y, Part, Part));
            }

            if (hat.HasFlag(JoystickHat.Right))
            {
                Renderer.RenderRectangleFill(new RectangleF(x + (Part * 2), y + Part, Part, Part));
            }

            if (hat.HasFlag(JoystickHat.Down))
            {
                Renderer.RenderRectangleFill(new RectangleF(x + Part, y + (Part * 2), Part, Part));
            }

            if (hat.HasFlag(JoystickHat.Left))
            {
                Renderer.RenderRectangleFill(new RectangleF(x, y + Part, Part, Part));
            }

            x += PartSize * 2;
        }
    }
}
