// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Numerics;
using bottlenoselabs.SDL;

namespace SdlExamples.More;

/// <summary>
///     A box to drag with the left button of the mouse. The wheel changes its size, and a double click puts it back.
/// </summary>
internal sealed class MouseInput(Game game) : Example(game)
{
    private const float StartSize = 100;
    private const float MinSize = 20;
    private const float MaxSize = 400;
    private const float SizePerWheelStep = 10;

    private static readonly Vector2 StartCenter = new(Width / 2f, Height / 2f);

    private readonly SortedSet<MouseButton> _pressedButtons = [];
    private Vector2 _mousePosition;
    private Vector2 _center = StartCenter;
    private float _size = StartSize;

    // From the box's center to where the mouse holds it
    private Vector2? _heldAt;

    private RectangleF Box => new(_center.X - (_size / 2), _center.Y - (_size / 2), _size, _size);

    public override void OnMouseMove(in MouseMoveEvent e)
    {
        // The event has the position in the window, which can have another size
        _mousePosition = Renderer.GetPositionFromWindow(e.Position);
        if (_heldAt != null)
        {
            _center = _mousePosition - _heldAt.Value;
        }
    }

    public override void OnMouseDown(in MouseButtonEvent e)
    {
        _pressedButtons.Add(e.MouseButton);
        _mousePosition = Renderer.GetPositionFromWindow(e.Position);
        if (e.MouseButton != MouseButton.Left || !Box.Contains(_mousePosition))
        {
            return;
        }

        if (e.ClicksCount == 2)
        {
            _center = StartCenter;
            _size = StartSize;
        }
        else
        {
            _heldAt = _mousePosition - _center;
        }
    }

    public override void OnMouseUp(in MouseButtonEvent e)
    {
        // It's told also if the mouse isn't in the window anymore
        _pressedButtons.Remove(e.MouseButton);
        if (e.MouseButton == MouseButton.Left)
        {
            _heldAt = null;
        }
    }

    public override void OnMouseWheel(in MouseWheelEvent e)
    {
        _size = Math.Clamp(_size + (e.Amount.Y * SizePerWheelStep), MinSize, MaxSize);
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();

        var isMouseOverBox = Box.Contains(_mousePosition);
        Renderer.DrawColor = _heldAt != null ? Rgba8U.Orange : isMouseOverBox ? Rgba8U.Yellow : Rgba8U.SlateGray;
        Renderer.RenderRectangleFill(Box);

        Renderer.DrawColor = Rgba8U.White;
        Renderer.RenderDebugText("Drag the box. The wheel changes its size, and a double click puts it back.", 8, 8);
        Renderer.RenderDebugText(string.Create(CultureInfo.InvariantCulture, $"Position: {_mousePosition.X:0}, {_mousePosition.Y:0}"), 8, 24);
        Renderer.RenderDebugText($"Buttons: {string.Join(", ", _pressedButtons)}", 8, 40);
        Renderer.Present();
    }
}
