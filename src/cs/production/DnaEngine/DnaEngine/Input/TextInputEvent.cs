// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct TextInputEvent
{
    public readonly Window Window;

    public readonly string Text;

    internal TextInputEvent(Window window, string text)
    {
        Window = window;
        Text = text;
    }
}
