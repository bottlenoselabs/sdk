// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.SDL;

namespace SdlExamples.More;

/// <summary>
///     A robot that walks while the arrow keys, or A and D, are held, and jumps once when the space bar is pressed. Holding is asked for in each
///     frame, and pressing is an event.
/// </summary>
internal sealed class KeyInput(Game game) : Example(game)
{
    private const int Scale = 6;
    private const int RobotWidth = Robot.Width * Scale;
    private const int RobotHeight = Robot.Height * Scale;
    private const int GroundY = 400;

    // In pixels and seconds. Y is down
    private const float WalkSpeed = 200;
    private const float JumpSpeed = 500;
    private const float Gravity = 1200;

    private Robot? _robot;

    // Of the robot's feet
    private Vector2 _position = new(Width / 2f, GroundY);
    private float _fallSpeed;
    private TimeSpan _walkTime;
    private bool _isFacingLeft;
    private string _lastKey = "none";

    public override bool TryStart()
    {
        return Robot.TryLoad(Game, out _robot);
    }

    public override void OnStop()
    {
        _robot?.Dispose();
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        // The button is a place on the keyboard, and the key is what's on it in the user's layout
        _lastKey = $"button {e.Button}, key {e.Key}, with {e.Modifiers}";

        // While it's held, the keyboard sends it again and again
        if (e.Button == KeyboardButton.Space && !e.IsRepeat && _position.Y == GroundY)
        {
            _fallSpeed = -JumpSpeed;
        }
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        var isLeft = Keyboard.IsButtonDown(KeyboardButton.Left) || Keyboard.IsButtonDown(KeyboardButton.A);
        var isRight = Keyboard.IsButtonDown(KeyboardButton.Right) || Keyboard.IsButtonDown(KeyboardButton.D);
        if (isLeft != isRight)
        {
            _isFacingLeft = isLeft;
            _walkTime += deltaTime;
        }
        else
        {
            _walkTime = TimeSpan.Zero;
        }

        var seconds = (float)deltaTime.TotalSeconds;
        var walkDirection = (isRight ? 1 : 0) - (isLeft ? 1 : 0);
        _fallSpeed += Gravity * seconds;
        _position += new Vector2(walkDirection * WalkSpeed, _fallSpeed) * seconds;
        _position.X = Math.Clamp(_position.X, RobotWidth / 2f, Width - (RobotWidth / 2f));
        if (_position.Y >= GroundY)
        {
            _position.Y = GroundY;
            _fallSpeed = 0;
        }
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = new Rgba8U(40, 50, 80, 255);
        Renderer.Clear();
        Renderer.DrawColor = new Rgba8U(90, 140, 70, 255);
        Renderer.RenderRectangleFill(new RectangleF(0, GroundY, Width, Height - GroundY));

        var source = Robot.GetFrameRectangle(Robot.GetFrame(_walkTime));
        var target = new RectangleF(_position.X - (RobotWidth / 2f), _position.Y - RobotHeight, RobotWidth, RobotHeight);
        var flipMode = _isFacingLeft ? FlipMode.Horizontal : FlipMode.None;
        Renderer.RenderTextureRotated(_robot!.Sheet, source, target, flipMode: flipMode);

        Renderer.DrawColor = Rgba8U.White;
        Renderer.RenderDebugText("Walk with the arrow keys, or A and D. Jump with the space bar.", 8, 8);
        Renderer.RenderDebugText($"Last key: {_lastKey}", 8, 24);
        Renderer.Present();
    }
}
