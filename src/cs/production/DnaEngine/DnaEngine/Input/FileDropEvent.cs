// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct FileDropEvent
{
    public readonly Window Window;

    public readonly string Path;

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
