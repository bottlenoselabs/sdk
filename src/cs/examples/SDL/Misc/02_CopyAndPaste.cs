// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/misc/02-clipboard of SDL: see README.md
using System.Globalization;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Misc;

/// <summary>
///     Copies the time, and pastes any text, also from and for other programs. SDL can copy other things than text too.
/// </summary>
internal sealed class CopyAndPaste(Game game) : RendererExample(game)
{
    private const string CopyText = "Click here to copy!";
    private const string PasteText = "Click here to paste!";
    private const int Character = Renderer2D.DebugTextCharacterSize;
    private const int LineHeight = Character + 2;
    private const int Margin = 5;

    // A button is as large as its text, with a margin around it
    private const int ButtonHeight = Character + (Margin * 2);
    private static readonly int CopyWidth = (CopyText.Length * Character) + (Margin * 2);
    private static readonly int PasteWidth = (PasteText.Length * Character) + (Margin * 2);

    private static readonly RectangleF TimeRectangle = new(30, 10, 390, ButtonHeight);
    private static readonly RectangleF CopyButton = new(450, 10, CopyWidth, ButtonHeight);
    private static readonly RectangleF PastedRectangle = new(10, 38, 620, 404);
    private static readonly RectangleF PasteButton = new((Width - PasteWidth) / 2, 452, PasteWidth, ButtonHeight);

    private string _pastedText = string.Empty;
    private bool _isCopyPressed;
    private bool _isPastePressed;

    private static string CurrentTime => DateTime.Now.ToString("dddd, MMMM d, yyyy   HH:mm:ss", CultureInfo.InvariantCulture);

    public override void OnMouseDown(in MouseButtonEvent e)
    {
        if (e.MouseButton == MouseButton.Left)
        {
            var position = Renderer.GetPositionFromWindow(e.Position);
            _isCopyPressed = CopyButton.Contains(position);
            _isPastePressed = PasteButton.Contains(position);
        }
    }

    public override void OnMouseUp(in MouseButtonEvent e)
    {
        if (e.MouseButton != MouseButton.Left)
        {
            return;
        }

        // Only if the mouse is still on the button, so that it's possible to change one's mind
        var position = Renderer.GetPositionFromWindow(e.Position);
        if (_isCopyPressed && CopyButton.Contains(position))
        {
            _ = Clipboard.TrySetText(CurrentTime);
        }
        else if (_isPastePressed && PasteButton.Contains(position))
        {
            _pastedText = Clipboard.GetText();
        }

        _isCopyPressed = false;
        _isPastePressed = false;
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();

        DrawBox(TimeRectangle, Rgba8U.Blue);
        Renderer.DrawColor = Rgba8U.Yellow;
        DrawCenteredText(CurrentTime, TimeRectangle.X + (TimeRectangle.Width / 2), TimeRectangle.Y + Margin);

        DrawBox(PastedRectangle, new Rgba8U(0, 53, 25, 255));
        Renderer.DrawColor = new Rgba8U(0, 219, 107, 255);
        DrawPastedText();

        DrawButton(CopyButton, CopyText, _isCopyPressed);
        DrawButton(PasteButton, PasteText, _isPastePressed);
        Renderer.Present();
    }

    private void DrawButton(
        RectangleF rectangle,
        string text,
        bool isPressed)
    {
        DrawBox(rectangle, isPressed ? new Rgba8U(0, 255, 0, 255) : Rgba8U.Red);
        Renderer.RenderDebugText(text, rectangle.X + Margin, rectangle.Y + Margin);
    }

    private void DrawBox(RectangleF rectangle, Rgba8U color)
    {
        Renderer.DrawColor = color;
        Renderer.RenderRectangleFill(rectangle);
        Renderer.DrawColor = Rgba8U.White;
        Renderer.RenderRectangle(rectangle);
    }

    // What doesn't fit is cut off, with some space left at the bottom
    private void DrawPastedText()
    {
        const int MaxLineLength = (620 - (Margin * 2)) / Character;
        var y = PastedRectangle.Y + Margin;
        foreach (var line in _pastedText.Split('\n'))
        {
            if (y + Character > PastedRectangle.Height)
            {
                break;
            }

            var text = line.TrimEnd('\r');
            Renderer.RenderDebugText(text[..Math.Min(text.Length, MaxLineLength)], PastedRectangle.X + Margin, y);
            y += LineHeight;
        }
    }
}
