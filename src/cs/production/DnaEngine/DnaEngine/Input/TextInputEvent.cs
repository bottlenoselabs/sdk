// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Someone entered text.
/// </summary>
[PublicAPI]
public readonly record struct TextInputEvent
{
    /// <summary>
    ///     The <see cref="bottlenoselabs.DnaEngine.Window" /> associated with the event.
    /// </summary>
    public readonly Window Window;

    /// <summary>
    ///     What to add to the text. It's often one character, but it can be a whole word, or an emoji, which is several <c>char</c>.
    /// </summary>
    public readonly string Text;

    internal TextInputEvent(Window window, string text)
    {
        Window = window;
        Text = text;
    }
}
