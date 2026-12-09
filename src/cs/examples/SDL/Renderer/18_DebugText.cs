// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

internal sealed class DebugText(Game game) : RendererExample(game)
{
    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();

        Renderer.DrawColor = Rgba8U.White;
        Renderer.RenderDebugText("Hello world!", 272, 100);
        Renderer.RenderDebugText("This is some debug text.", 224, 150);

        Renderer.DrawColor = new Rgba8U(51, 102, 255, 255);
        Renderer.RenderDebugText("You can do it in different colors.", 184, 200);

        Renderer.DrawColor = Rgba8U.White;
        Renderer.Scale = new Vector2(4);
        Renderer.RenderDebugText("It can be scaled.", 14, 65);
        Renderer.Scale = Vector2.One;

        Renderer.RenderDebugText("This only does ASCII chars. So this laughing emoji won't draw: 🤣", 64, 350);

        var text = $"(This program has been running for {(int)Time.TotalSeconds} seconds.)";
        var textWidth = text.Length * Renderer2D.DebugTextCharacterSize;
        Renderer.RenderDebugText(text, (Width - textWidth) / 2, 400);
        Renderer.Present();
    }
}
