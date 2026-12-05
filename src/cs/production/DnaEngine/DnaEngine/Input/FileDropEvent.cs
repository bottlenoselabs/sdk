// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines an event for a file that's dropped on a window.
/// </summary>
[PublicAPI]
public readonly record struct FileDropEvent
{
    /// <summary>
    ///     The <see cref="bottlenoselabs.DnaEngine.Window" /> associated with the event.
    /// </summary>
    public readonly Window Window;

    /// <summary>
    ///     The full path of the file or folder.
    /// </summary>
    public readonly string Path;

    /// <summary>
    ///     Where it's dropped, relative to the <see cref="Window" />.
    /// </summary>
    public readonly Vector2 Position;

    internal FileDropEvent(
        Window window,
        string path,
        Vector2 position)
    {
        Window = window;
        Path = path;
        Position = position;
    }
}
