// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using bottlenoselabs.SDL;

namespace SdlExamples;

/// <summary>
///     One example. <see cref="Game" /> creates it when it's shown, and stops it when another one is.
/// </summary>
internal abstract class Example(Game game)
{
    /// <summary>
    ///     The size that the examples draw for. The renderer fits it into the window.
    /// </summary>
    public const int Width = 640;

    /// <inheritdoc cref="Width" />
    public const int Height = 480;

    /// <summary>
    ///     Gets or sets how long the example has been running.
    /// </summary>
    public TimeSpan Time { get; set; }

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
    ///     Creates what the example needs.
    /// </summary>
    /// <returns><c>false</c> if something couldn't be created. The engine logs why.</returns>
    public virtual bool TryStart()
    {
        return true;
    }

    /// <summary>
    ///     Disposes what <see cref="TryStart" /> created, also if it failed halfway.
    /// </summary>
    public virtual void OnStop()
    {
    }

    public virtual void OnUpdate(TimeSpan deltaTime)
    {
    }

    /// <summary>
    ///     Draws one frame.
    /// </summary>
    public abstract void OnDraw();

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
