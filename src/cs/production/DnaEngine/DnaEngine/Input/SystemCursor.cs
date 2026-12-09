// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public enum SystemCursor
{
    Default = SDL_SystemCursor.SDL_SYSTEM_CURSOR_DEFAULT,

    Text = SDL_SystemCursor.SDL_SYSTEM_CURSOR_TEXT,

    Wait = SDL_SystemCursor.SDL_SYSTEM_CURSOR_WAIT,

    Crosshair = SDL_SystemCursor.SDL_SYSTEM_CURSOR_CROSSHAIR,

    Progress = SDL_SystemCursor.SDL_SYSTEM_CURSOR_PROGRESS,

    NorthwestSoutheastResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_NWSE_RESIZE,

    NortheastSouthwestResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_NESW_RESIZE,

    EastWestResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_EW_RESIZE,

    NorthSouthResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_NS_RESIZE,

    Move = SDL_SystemCursor.SDL_SYSTEM_CURSOR_MOVE,

    NotAllowed = SDL_SystemCursor.SDL_SYSTEM_CURSOR_NOT_ALLOWED,

    Pointer = SDL_SystemCursor.SDL_SYSTEM_CURSOR_POINTER,

    NorthwestResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_NW_RESIZE,

    NorthResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_N_RESIZE,

    NortheastResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_NE_RESIZE,

    EastResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_E_RESIZE,

    SoutheastResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_SE_RESIZE,

    SouthResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_S_RESIZE,

    SouthwestResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_SW_RESIZE,

    WestResize = SDL_SystemCursor.SDL_SYSTEM_CURSOR_W_RESIZE
}
