// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.SDL;

namespace SdlExamples.More;

/// <summary>
///     Draws an image flipped, so a robot that walks to the left doesn't need pictures of its own. It can be rotated at the same time: it's flipped
///     first, and then rotated.
/// </summary>
internal sealed class Flipping(Game game) : Example(game)
{
    private const int Scale = 6;
    private const int RobotWidth = Robot.Width * Scale;
    private const int RobotHeight = Robot.Height * Scale;
    private const int ColumnWidth = Width / 4;
    private const int DegreesPerSecond = 90;

    private static readonly ImmutableArray<(FlipMode Mode, string Name)> Columns =
    [
        (FlipMode.None, "Not flipped"),
        (FlipMode.Horizontal, "Horizontal"),
        (FlipMode.Vertical, "Vertical"),
        (FlipMode.HorizontalAndVertical, "Both")
    ];

    private Robot? _robot;

    public override bool TryStart()
    {
        return Robot.TryLoad(Game, out _robot);
    }

    public override void OnStop()
    {
        _robot?.Dispose();
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.SlateGray;
        Renderer.Clear();

        var angle = (float)(Time.TotalSeconds * DegreesPerSecond % 360);
        for (var i = 0; i < Columns.Length; i++)
        {
            var (mode, name) = Columns[i];
            var centerX = (i + 0.5f) * ColumnWidth;
            DrawRobot(centerX, 160, 0, mode);
            DrawRobot(centerX, 350, angle, mode);
            Renderer.DrawColor = Rgba8U.White;
            DrawCenteredText(name, centerX, 60);
        }

        Renderer.Present();
    }

    private void DrawRobot(
        float centerX,
        float centerY,
        float angle,
        FlipMode flipMode)
    {
        var source = Robot.GetFrameRectangle(Robot.GetFrame(Time));
        var target = new RectangleF(centerX - (RobotWidth / 2f), centerY - (RobotHeight / 2f), RobotWidth, RobotHeight);
        Renderer.RenderTextureRotated(_robot!.Sheet, source, target, angle, flipMode: flipMode);
    }
}
