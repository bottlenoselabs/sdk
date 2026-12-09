// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

internal sealed class Clear(Game game) : RendererExample(game)
{
    public override void OnDraw()
    {
        var seconds = (float)Time.TotalSeconds;
        var red = 0.5f + (0.5f * MathF.Sin(seconds));
        var green = 0.5f + (0.5f * MathF.Sin(seconds + (MathF.Tau / 3)));
        var blue = 0.5f + (0.5f * MathF.Sin(seconds + (MathF.Tau * 2 / 3)));
        Renderer.DrawColorF = new Rgba32F(red, green, blue, 1);
        Renderer.Clear();

        Renderer.Present();
    }
}
