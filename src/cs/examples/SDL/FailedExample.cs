// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL;

internal sealed class FailedExample(Game game, string name) : RendererExample(game)
{
    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();
        Renderer.DrawColor = Rgba8U.White;
        DrawCenteredText($"{name} doesn't work here. The log says why.", Width / 2, Height / 2);
        Renderer.Present();
    }
}
