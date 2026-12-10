// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Paddles;

[Without<Hidden>]
internal partial struct DrawBoxesSystem : ISystem
{
    public Renderer2D Renderer;

    public void Execute(in Position position, in Box box)
    {
        Renderer.DrawColor = box.Color;
        Renderer.RenderRectangleFill(new RectangleF
        {
            X = position.Value.X,
            Y = position.Value.Y,
            Width = box.Size.X,
            Height = box.Size.Y
        });
    }
}
