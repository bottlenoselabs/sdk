// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL;

/// <summary>
///     An example that draws with the window's 2D renderer, which fits what it draws into the window.
/// </summary>
internal abstract class RendererExample(Game game) : Example
{
    protected Game Game { get; } = game;

    protected Renderer2D Renderer => Game.Window.Renderer!;

    /// <summary>
    ///     Gets a number that goes from 1 to -1 in a second, back to 1 in the next one, and so on.
    /// </summary>
    protected float Swing
    {
        get
        {
            var seconds = (float)(Time.TotalSeconds % 2);
            return seconds < 1 ? 1 - (seconds * 2) : (seconds * 2) - 3;
        }
    }

    /// <summary>
    ///     Writes a text with its center at a position from the left.
    /// </summary>
    protected void DrawCenteredText(
        string text,
        float centerX,
        float y)
    {
        var width = text.Length * Renderer2D.DebugTextCharacterSize;
        Renderer.RenderDebugText(text, centerX - (width / 2f), y);
    }

    /// <summary>
    ///     Loads an image to draw. A <see cref="Surface" /> has its pixels for the CPU, and a <see cref="Texture" /> for the GPU.
    /// </summary>
    protected bool TryLoadTexture(string path, [NotNullWhen(true)] out Texture? texture)
    {
        texture = null;
        if (!Game.FileSystem.TryLoadImage(path, out var surface))
        {
            return false;
        }

        using (surface)
        {
            texture = Renderer.CreateTextureFrom(surface);
            return true;
        }
    }
}
