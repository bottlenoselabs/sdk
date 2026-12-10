// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL;

internal abstract class RendererExample(Game game) : Example
{
    protected Game Game { get; } = game;

    protected Renderer2D Renderer => Game.Window.Renderer!;

    protected float Swing
    {
        get
        {
            var seconds = (float)(Time.TotalSeconds % 2);
            return seconds < 1 ? 1 - (seconds * 2) : (seconds * 2) - 3;
        }
    }

    protected void DrawCenteredText(
        string text,
        float centerX,
        float y)
    {
        var width = text.Length * Renderer2D.DebugTextCharacterSize;
        Renderer.RenderDebugText(text, centerX - (width / 2f), y);
    }

    protected bool TryLoadTexture(string path, [NotNullWhen(true)] out Texture? texture)
    {
        texture = null;
        if (!Game.FileSystem.LoadImage(path).TryGetValue(out var surface))
        {
            return false;
        }

        using (surface)
        {
            return Renderer.CreateTextureFrom(surface).TryGetValue(out texture);
        }
    }
}
