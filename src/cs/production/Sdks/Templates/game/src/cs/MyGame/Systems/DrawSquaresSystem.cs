using bottlenoselabs.DnaEngine;

namespace MyGame;

internal partial struct DrawSquaresSystem : ISystem
{
    public Renderer2D Renderer;

    public void Execute(in Position position, in Square square)
    {
        Renderer.DrawColor = square.Color;
        Renderer.RenderRectangleFill(new RectangleF
        {
            X = position.Value.X,
            Y = position.Value.Y,
            Width = square.Size,
            Height = square.Size
        });
    }
}
