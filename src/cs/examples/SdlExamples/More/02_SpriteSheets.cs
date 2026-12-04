// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.SDL;

namespace SdlExamples.More;

/// <summary>
///     An animation whose pictures are all in one image, next to each other. It's drawn a part at a time, so only one texture is needed.
/// </summary>
internal sealed class SpriteSheets(Game game) : Example(game)
{
    private const int SheetScale = 6;
    private const int RobotScale = 12;

    private static readonly RectangleF SheetTarget = GetTarget(40, Robot.FramesCount * Robot.Width, SheetScale);
    private static readonly RectangleF RobotTarget = GetTarget(210, Robot.Width, RobotScale);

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

        // The whole image, with a frame around the picture that's shown now
        var frame = Robot.GetFrame(Time);
        var source = Robot.GetFrameRectangle(frame);
        Renderer.RenderTexture(_robot!.Sheet, null, SheetTarget);
        Renderer.DrawColor = Rgba8U.Yellow;
        Renderer.RenderRectangle(new RectangleF(
            SheetTarget.X + (source.X * SheetScale),
            SheetTarget.Y + (source.Y * SheetScale),
            source.Width * SheetScale,
            source.Height * SheetScale));

        Renderer.RenderTexture(_robot.Sheet, source, RobotTarget);
        Renderer.DrawColor = Rgba8U.White;
        DrawCenteredText($"Picture {frame + 1} of {Robot.FramesCount}", Width / 2f, 180);
        Renderer.Present();
    }

    // In the center from left to right
    private static RectangleF GetTarget(
        float y,
        int width,
        int scale)
    {
        var scaledWidth = width * scale;
        return new RectangleF((Width - scaledWidth) / 2f, y, scaledWidth, Robot.Height * scale);
    }
}
