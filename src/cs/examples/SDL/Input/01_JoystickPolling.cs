// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/input/01-joystick-polling of SDL: see README.md
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Input;

/// <summary>
///     Shows what's pressed on the first joystick, by asking for it in each frame. That's simple, but misses a button that's pressed and released
///     within one frame. For what each button of a gamepad is, see <see cref="GamepadPolling" />.
/// </summary>
internal sealed class JoystickPolling(Game game) : RendererExample(game)
{
    private const float PartSize = 30;

    // A color for each axis, button and hat
    private readonly Rgba8U[] _colors = new Rgba8U[64];

    private Size WindowSize => Game.Window.Size;

    public override bool TryStart()
    {
        // This uses the window's own size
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

        // Joysticks can be connected and disconnected at any time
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

    // Bars that go from the center to the left or right. What each of them is on the joystick isn't known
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

    // Squares at the top, which have a color when they're pressed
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

    // Crosses at the bottom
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

            // Two of them at once are a diagonal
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
