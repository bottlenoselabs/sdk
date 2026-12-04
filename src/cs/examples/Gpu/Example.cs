// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.SDL;

namespace Gpu;

/// <summary>
///     One example. <see cref="Game" /> creates it when it's shown, and stops it when another one is.
/// </summary>
internal abstract class Example(Game game)
{
    /// <summary>
    ///     Gets what the example shows now, and the keys that change it, for the window's title.
    /// </summary>
    public virtual string Status => string.Empty;

    protected Game Game { get; } = game;

    protected Window Window => Game.Window;

    protected GpuDevice Device => Game.Device;

    /// <summary>
    ///     Creates what the example needs on the GPU.
    /// </summary>
    /// <returns><c>false</c> if something couldn't be created. The engine logs why.</returns>
    public abstract bool TryStart();

    /// <summary>
    ///     Disposes what <see cref="TryStart" /> created, also if it failed halfway.
    /// </summary>
    public virtual void OnStop()
    {
    }

    public virtual void OnKeyDown(KeyboardKey key)
    {
    }

    public virtual void OnUpdate(TimeSpan deltaTime)
    {
    }

    /// <summary>
    ///     Draws one frame.
    /// </summary>
    public abstract void OnDraw();
}
