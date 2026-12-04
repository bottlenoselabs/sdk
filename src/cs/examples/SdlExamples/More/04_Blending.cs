// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.SDL;

namespace SdlExamples.More;

/// <summary>
///     All ways to mix an image with what's behind it. The image is an orange light, whose pixels are more transparent the farther they're from its
///     center. <see cref="Texture.Alpha" /> goes up and down, which makes all of it more or less transparent.
/// </summary>
internal sealed class Blending(Game game) : Example(game)
{
    private const int ColumnWidth = Width / 5;
    private const int StripeHeight = 40;
    private const int LightsCount = 3;

    private static readonly ImmutableArray<(BlendMode Mode, string Name)> Columns =
    [
        (BlendMode.None, "None"),
        (BlendMode.Alpha, "Alpha"),
        (BlendMode.Add, "Add"),
        (BlendMode.Modulate, "Modulate"),
        (BlendMode.Multiply, "Multiply")
    ];

    private static readonly ImmutableArray<Rgba8U> StripeColors =
    [
        new(40, 50, 80, 255),
        new(70, 130, 180, 255),
        new(110, 170, 100, 255),
        new(230, 230, 230, 255)
    ];

    private Texture? _light;

    public override bool TryStart()
    {
        if (!TryLoadTexture("Images/light.png", out _light))
        {
            return false;
        }

        // The image is white, so it can have any color
        _light.Color = new Rgb8U(255, 160, 60);
        return true;
    }

    public override void OnStop()
    {
        _light?.Dispose();
    }

    public override void OnDraw()
    {
        for (var y = 0; y < Height; y += StripeHeight)
        {
            Renderer.DrawColor = StripeColors[y / StripeHeight % StripeColors.Length];
            Renderer.RenderRectangleFill(new RectangleF(0, y, Width, StripeHeight));
        }

        // From 255 to 0 and back
        _light!.Alpha = (byte)((Swing + 1) / 2 * 255);
        for (var i = 0; i < Columns.Length; i++)
        {
            var (mode, name) = Columns[i];
            _light.BlendMode = mode;
            for (var light = 0; light < LightsCount; light++)
            {
                // They overlap, to show how lights add up
                var y = 60 + (light * ColumnWidth * 3 / 4);
                Renderer.RenderTexture(_light, null, new RectangleF(i * ColumnWidth, y, ColumnWidth, ColumnWidth));
            }

            DrawLabel(name, (i + 0.5f) * ColumnWidth, 20);
        }

        DrawLabel($"Alpha: {_light.Alpha}", Width / 2f, 450);
        Renderer.Present();
    }

    private void DrawLabel(
        string text,
        float centerX,
        float y)
    {
        var width = (text.Length + 2) * Renderer2D.DebugTextCharacterSize;
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.RenderRectangleFill(new RectangleF(centerX - (width / 2f), y - 4, width, 16));
        Renderer.DrawColor = Rgba8U.White;
        DrawCenteredText(text, centerX, y);
    }
}
