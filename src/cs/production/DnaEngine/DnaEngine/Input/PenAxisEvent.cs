// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The pressure, the tilt, or something else that a pen measures changed.
/// </summary>
[PublicAPI]
public readonly record struct PenAxisEvent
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
    ///     What changed.
    /// </summary>
    public readonly PenAxis Axis;

    /// <summary>
    ///     Its value now. See <see cref="PenAxis" />.
    /// </summary>
    public readonly float Value;

    internal PenAxisEvent(
        Window window,
        int penId,
        PenAxis axis,
        float value)
    {
        Window = window;
        PenId = penId;
        Axis = axis;
        Value = value;
    }
}
