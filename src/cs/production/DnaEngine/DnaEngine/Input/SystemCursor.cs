// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A cursor of the operating system, for <see cref="Cursor.TryCreateSystem" />.
/// </summary>
[PublicAPI]
public enum SystemCursor
{
    /// <summary>
    ///     The usual cursor, usually an arrow.
    /// </summary>
    Default = SDL_SystemCursor.SDL_SYSTEM_CURSOR_DEFAULT,

    /// <summary>
    ///     Over text that can be selected, usually an I-beam.
    /// </summary>
    Text = SDL_SystemCursor.SDL_SYSTEM_CURSOR_TEXT,

    /// <summary>
    ///     While the application is busy, such as an hourglass or a watch.
    /// </summary>
    Wait = SDL_SystemCursor.SDL_SYSTEM_CURSOR_WAIT,

    /// <summary>
    ///     A crosshair.
    /// </summary>
    Crosshair = SDL_SystemCursor.SDL_SYSTEM_CURSOR_CROSSHAIR,

    /// <summary>
    ///     While the application is busy but can still be used, usually an arrow with an hourglass or a watch.
    /// </summary>
    Progress = SDL_SystemCursor.SDL_SYSTEM_CURSOR_PROGRESS,

    /// <summary>
    ///     A double arrow from the top left to the bottom right.
    /// </summary>
    NorthwestSoutheastResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_NWSE_RESIZE,

    /// <summary>
    ///     A double arrow from the top right to the bottom left.
    /// </summary>
    NortheastSouthwestResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_NESW_RESIZE,

    /// <summary>
    ///     A double arrow from the left to the right.
    /// </summary>
    EastWestResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_EW_RESIZE,

    /// <summary>
    ///     A double arrow from the top to the bottom.
    /// </summary>
    NorthSouthResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_NS_RESIZE,

    /// <summary>
    ///     Arrows in four directions, for moving something.
    /// </summary>
    Move = SDL_SystemCursor.SDL_SYSTEM_CURSOR_MOVE,

    /// <summary>
    ///     What's under it can't be used, usually a slashed circle.
    /// </summary>
    NotAllowed = SDL_SystemCursor.SDL_SYSTEM_CURSOR_NOT_ALLOWED,

    /// <summary>
    ///     Over a link or a button, usually a pointing hand.
    /// </summary>
    Pointer = SDL_SystemCursor.SDL_SYSTEM_CURSOR_POINTER,

    /// <summary>
    ///     For resizing from the top left corner.
    /// </summary>
    NorthwestResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_NW_RESIZE,

    /// <summary>
    ///     For resizing from the top edge.
    /// </summary>
    NorthResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_N_RESIZE,

    /// <summary>
    ///     For resizing from the top right corner.
    /// </summary>
    NortheastResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_NE_RESIZE,

    /// <summary>
    ///     For resizing from the right edge.
    /// </summary>
    EastResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_E_RESIZE,

    /// <summary>
    ///     For resizing from the bottom right corner.
    /// </summary>
    SoutheastResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_SE_RESIZE,

    /// <summary>
    ///     For resizing from the bottom edge.
    /// </summary>
    SouthResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_S_RESIZE,

    /// <summary>
    ///     For resizing from the bottom left corner.
    /// </summary>
    SouthwestResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_SW_RESIZE,

    /// <summary>
    ///     For resizing from the left edge.
    /// </summary>
    WestResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_W_RESIZE
}
