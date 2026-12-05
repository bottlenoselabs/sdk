// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A pen moved, over the surface or on it.
/// </summary>
[PublicAPI]
public readonly record struct PenMoveEvent
{
    /// <summary>
    ///     The <see cref="bottlenoselabs.DnaEngine.Window" /> associated with the event.
    /// </summary>
    public readonly Window Window;

    /// <summary>
    ///     Which pen it is. It's another one each time the pen comes close to the surface.
    /// </summary>
    public readonly int PenId;

    /// <summary>
    ///     The position of the pen relative to the <see cref="Window" />.
    /// </summary>
    public readonly Vector2 Position;

    /// <summary>
    ///     Determines whether the pen touches the surface.
    /// </summary>
    public readonly bool IsDown;

    internal PenMoveEvent(
        Window window,
        int penId,
        Vector2 position,
        bool isDown)
    {
        Window = window;
        PenId = penId;
        Position = position;
        IsDown = isDown;
    }
}
