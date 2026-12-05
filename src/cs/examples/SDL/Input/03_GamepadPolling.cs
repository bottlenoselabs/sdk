// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/input/03-gamepad-polling of SDL: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Input;

/// <summary>
///     Shows what's pressed on the first gamepad, on a picture of one, by asking for it in each frame. All gamepads have the same buttons here,
///     so games usually use this, and not <see cref="JoystickPolling" />.
/// </summary>
internal sealed class GamepadPolling(Game game) : RendererExample(game)
{
    // Where the buttons are in the picture. There are others, such as on the back, but these are enough here
    private static readonly (GamepadButton Button, RectangleF Rectangle)[] Buttons =
    [
        (GamepadButton.South, new RectangleF(497, 266, 38, 38)),
        (GamepadButton.East, new RectangleF(550, 217, 38, 38)),
        (GamepadButton.West, new RectangleF(445, 221, 38, 38)),
        (GamepadButton.North, new RectangleF(499, 173, 38, 38)),
        (GamepadButton.Back, new RectangleF(235, 228, 32, 29)),
        (GamepadButton.Guide, new RectangleF(287, 195, 69, 69)),
        (GamepadButton.Start, new RectangleF(377, 228, 32, 29)),
        (GamepadButton.LeftStick, new RectangleF(91, 234, 63, 63)),
        (GamepadButton.RightStick, new RectangleF(381, 354, 63, 63)),
        (GamepadButton.LeftShoulder, new RectangleF(74, 73, 102, 29)),
        (GamepadButton.RightShoulder, new RectangleF(468, 73, 102, 29)),
        (GamepadButton.DPadUp, new RectangleF(207, 316, 32, 32)),
        (GamepadButton.DPadDown, new RectangleF(207, 384, 32, 32)),
        (GamepadButton.DPadLeft, new RectangleF(173, 351, 32, 32)),
        (GamepadButton.DPadRight, new RectangleF(242, 351, 32, 32)),
        (GamepadButton.Misc1, new RectangleF(310, 286, 23, 27))
    ];

    // Sticks and triggers can be a little off 0 when nobody touches them
    private const float SmallestMove = 0.03f;

    private static readonly TimeSpan TimeAfterMove = TimeSpan.FromSeconds(0.5);

    private Texture? _texture;
    private TimeSpan _leftStickEndTime;
    private TimeSpan _rightStickEndTime;

    public override bool TryStart()
    {
        // The picture fills the window, also when it has another shape
        Renderer.SetLogicalSize(Width, Height, LogicalPresentation.Stretch);
        return TryLoadTexture("Images/gamepad_front.png", out _texture);
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.White;
        Renderer.Clear();

        if (Game.Gamepads.Count == 0)
        {
            Renderer.DrawColor = Rgba8U.Blue;
            DrawCenteredText("Plug in a gamepad, please.", Width / 2, (Height - Renderer2D.DebugTextCharacterSize) / 2);
        }
        else
        {
            DrawGamepad(Game.Gamepads[0]);
        }

        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }

    private void DrawGamepad(Gamepad gamepad)
    {
        Renderer.RenderTexture(_texture!);

        Renderer.DrawColor = new Rgba8U(0, 255, 0, 255);
        foreach (var (button, rectangle) in Buttons)
        {
            if (gamepad.IsButtonDown(button))
            {
                Renderer.RenderRectangleFill(rectangle);
            }
        }

        Renderer.DrawColor = Rgba8U.Blue;
        DrawStick(gamepad.LeftStick, new Vector2(107, 252), ref _leftStickEndTime);
        DrawStick(gamepad.RightStick, new Vector2(397, 370), ref _rightStickEndTime);
        DrawTrigger(gamepad.LeftTrigger, 127);
        DrawTrigger(gamepad.RightTrigger, 481);
        DrawCenteredText(gamepad.Name, Width / 2, Height - Renderer2D.DebugTextCharacterSize - 2);
    }

    // A square while the stick moves, and for half a second after that
    private void DrawStick(
        Vector2 stick,
        Vector2 center,
        ref TimeSpan endTime)
    {
        if (MathF.Abs(stick.X) > SmallestMove || MathF.Abs(stick.Y) > SmallestMove)
        {
            endTime = Time + TimeAfterMove;
        }

        if (Time < endTime)
        {
            var position = center + (stick * 30);
            Renderer.RenderRectangleFill(new RectangleF(position.X, position.Y, 30, 30));
        }
    }

    // A bar that grows upwards
    private void DrawTrigger(float trigger, float x)
    {
        if (trigger > SmallestMove)
        {
            const float Bottom = 66;
            var height = trigger * 65;
            Renderer.RenderRectangleFill(new RectangleF(x, Bottom - height, 37, height));
        }
    }
}
