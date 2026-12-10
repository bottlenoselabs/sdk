// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.UI;

public sealed partial class GameUI
{
    private static readonly TimeSpan RepeatFirstDelay = TimeSpan.FromSeconds(0.4);
    private static readonly TimeSpan RepeatDelay = TimeSpan.FromSeconds(0.12);

    private const float StickThreshold = 0.5f;

    private readonly List<UIFocusable> _focusables = [];
    private int _focusedId;
    private int _pressedId;
    private bool _isMouseDown;
    private int _clickedId;
    private int _nextClickedId;
    private bool _isCancelPressed;
    private bool _isNextCancelPressed;
    private Vector2 _stick;
    private Vector2 _heldDirection;
    private Vector2 _stickDirection;
    private TimeSpan _repeatCountdown;

    public bool IsCancelPressed => _isCancelPressed;

    public bool IsMouseOverPanel { get; private set; }

    public void HandleEvent(in SDL_Event e)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("GameUI.HandleEvent is for a UI that isn't disposed, and this one was disposed.");
            return;
        }

        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_KEY_DOWN when e.key.windowID.Data == _windowId:
                HandleKeyDown(e.key);
                break;
            case SDL_EventType.SDL_EVENT_KEY_UP when IsAcceptKey(e.key.scancode):
                HandleAcceptUp();
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN:
                HandleGamepadButtonDown((SDL_GamepadButton)e.gbutton.button);
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP:
                HandleGamepadButtonUp((SDL_GamepadButton)e.gbutton.button);
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION:
                HandleGamepadAxis((SDL_GamepadAxis)e.gaxis.axis, e.gaxis.value);
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_MOTION when e.motion.windowID.Data == _windowId:
                Hover(GetPointer(e.motion.x, e.motion.y));
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN when e.button.windowID.Data == _windowId && e.button.button == SDL_BUTTON_LEFT:
                var pressedId = FindButtonUnderMouse(GetPointer(e.button.x, e.button.y));
                _isMouseDown = true;
                _pressedId = pressedId;
                if (pressedId != 0)
                {
                    _focusedId = pressedId;
                }

                break;
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP when e.button.button == SDL_BUTTON_LEFT:
                var releasedId = e.button.windowID.Data == _windowId ? FindButtonUnderMouse(GetPointer(e.button.x, e.button.y)) : 0;
                if (releasedId != 0 && releasedId == _pressedId)
                {
                    _nextClickedId = releasedId;
                }

                _isMouseDown = false;
                _pressedId = 0;
                break;
        }
    }

    public void BeginButton(
        int id,
        Vector2 size = default,
        bool isSelected = false,
        UIAlignment alignment = UIAlignment.Center)
    {
        var buttonId = ToButtonId(_panelId, id);
        var style =
            buttonId == _pressedId ? Style.PressedButton :
            buttonId == _focusedId ? Style.FocusedButton :
            isSelected ? Style.SelectedButton :
            Style.Button;
        Push(ContainerKind.Button, size, Style.Padding, Style.Spacing, style, alignment);
        Current.ButtonId = buttonId;
    }

    public bool EndButton()
    {
        return EndButton(out _);
    }

    public bool EndButton(out bool isFocused)
    {
        var buttonId = Current.ButtonId;
        var (position, size) = Pop(ContainerKind.Button);
        _focusables.Add(new UIFocusable(buttonId, _panels.Count - 1, position, size));
        isFocused = buttonId == _focusedId;
        return buttonId == _clickedId;
    }

    public bool Button(
        ReadOnlySpan<char> label,
        Vector2 size = default,
        bool isSelected = false)
    {
        BeginButton(string.GetHashCode(label, StringComparison.Ordinal), size, isSelected);
        Text(label);
        return EndButton();
    }

    public void Focus(int panelId, int id)
    {
        _focusedId = ToButtonId(panelId, id);
    }

    public bool TryGetButtonCenterInWindow(
        int panelId,
        int id,
        out Vector2 windowPosition)
    {
        windowPosition = default;
        var index = FindFocusable(ToButtonId(panelId, id));
        if (index < 0)
        {
            return false;
        }

        var button = _focusables[index];
        var panel = _panels[button.PanelIndex];
        var center = button.Position + (button.Size / 2);
        var panelToClip = panel.Placement.Transform * panel.Placement.ViewProjection;
        var windowSize = new Vector2(_window.Size.Width, _window.Size.Height);
        return UIPlacement.TryProjectToScreen(new Vector3(center, 0), panelToClip, windowSize, out windowPosition);
    }

    private static int ToButtonId(int panelId, int id)
    {
        var buttonId = HashCode.Combine(panelId, id);
        return buttonId == 0 ? 1 : buttonId;
    }

    private void BeginInputFrame(TimeSpan deltaTime)
    {
        _clickedId = _nextClickedId;
        _nextClickedId = 0;
        _isCancelPressed = _isNextCancelPressed;
        _isNextCancelPressed = false;

        if (_heldDirection == Vector2.Zero)
        {
            return;
        }

        _repeatCountdown -= deltaTime;
        if (_repeatCountdown <= TimeSpan.Zero)
        {
            _repeatCountdown += RepeatDelay;
            MoveFocus(_heldDirection);
        }
    }

    private void EndInputFrame()
    {
        if (_focusables.Count == 0)
        {
            return;
        }

        if (FindFocusable(_focusedId) < 0)
        {
            _focusedId = _focusables[0].Id;
        }
    }

    private int FindFocusable(int id)
    {
        for (var i = 0; i < _focusables.Count; i++)
        {
            if (_focusables[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private void HandleKeyDown(in SDL_KeyboardEvent key)
    {
        switch (key.scancode)
        {
            case SDL_Scancode.SDL_SCANCODE_UP:
                MoveFocus(-Vector2.UnitY);
                break;
            case SDL_Scancode.SDL_SCANCODE_DOWN:
                MoveFocus(Vector2.UnitY);
                break;
            case SDL_Scancode.SDL_SCANCODE_LEFT:
                MoveFocus(-Vector2.UnitX);
                break;
            case SDL_Scancode.SDL_SCANCODE_RIGHT:
                MoveFocus(Vector2.UnitX);
                break;
            case var scancode when IsAcceptKey(scancode) && !key.repeat:
                PressFocused();
                break;
            case SDL_Scancode.SDL_SCANCODE_ESCAPE or SDL_Scancode.SDL_SCANCODE_BACKSPACE when !key.repeat:
                _isNextCancelPressed = true;
                break;
            default:
                break;
        }
    }

    private static bool IsAcceptKey(SDL_Scancode scancode)
    {
        return scancode is SDL_Scancode.SDL_SCANCODE_RETURN or SDL_Scancode.SDL_SCANCODE_KP_ENTER or SDL_Scancode.SDL_SCANCODE_SPACE;
    }

    private void HandleGamepadButtonDown(SDL_GamepadButton button)
    {
        switch (button)
        {
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_UP:
                HoldDirection(-Vector2.UnitY);
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_DOWN:
                HoldDirection(Vector2.UnitY);
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_LEFT:
                HoldDirection(-Vector2.UnitX);
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT:
                HoldDirection(Vector2.UnitX);
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH:
                PressFocused();
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_EAST:
                _isNextCancelPressed = true;
                break;
            default:
                break;
        }
    }

    private void HandleGamepadButtonUp(SDL_GamepadButton button)
    {
        switch (button)
        {
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_UP:
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_DOWN:
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_LEFT:
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT:
                _heldDirection = _stickDirection;
                _repeatCountdown = RepeatFirstDelay;
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH:
                HandleAcceptUp();
                break;
            default:
                break;
        }
    }

    private void HandleGamepadAxis(SDL_GamepadAxis axis, short value)
    {
        var pushed = value / (float)short.MaxValue;
        switch (axis)
        {
            case SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX:
                _stick.X = pushed;
                break;
            case SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY:
                _stick.Y = pushed;
                break;
            default:
                return;
        }

        var direction = Vector2.Zero;
        if (MathF.Max(MathF.Abs(_stick.X), MathF.Abs(_stick.Y)) >= StickThreshold)
        {
            direction = MathF.Abs(_stick.X) >= MathF.Abs(_stick.Y)
                ? new Vector2(MathF.Sign(_stick.X), 0)
                : new Vector2(0, MathF.Sign(_stick.Y));
        }

        if (direction == _stickDirection)
        {
            return;
        }

        _stickDirection = direction;
        if (direction == Vector2.Zero)
        {
            _heldDirection = Vector2.Zero;
            return;
        }

        HoldDirection(direction);
    }

    private void HoldDirection(Vector2 direction)
    {
        _heldDirection = direction;
        _repeatCountdown = RepeatFirstDelay;
        MoveFocus(direction);
    }

    private void PressFocused()
    {
        if (_focusedId == 0)
        {
            return;
        }

        _pressedId = _focusedId;
        _nextClickedId = _focusedId;
    }

    private void HandleAcceptUp()
    {
        if (!_isMouseDown)
        {
            _pressedId = 0;
        }
    }

    private void MoveFocus(Vector2 direction)
    {
        var focusedIndex = FindFocusable(_focusedId);
        if (focusedIndex < 0)
        {
            if (_focusables.Count > 0)
            {
                _focusedId = _focusables[0].Id;
            }

            return;
        }

        var focused = _focusables[focusedIndex];
        var focusedCenter = focused.Position + (focused.Size / 2);
        var bestScore = float.MaxValue;
        foreach (var candidate in _focusables)
        {
            if (candidate.PanelIndex != focused.PanelIndex || candidate.Id == focused.Id)
            {
                continue;
            }

            var toCandidate = candidate.Position + (candidate.Size / 2) - focusedCenter;
            var distanceAhead = Vector2.Dot(toCandidate, direction);
            if (distanceAhead <= 0.5f)
            {
                continue;
            }

            var sidewaysDirection = new Vector2(-direction.Y, direction.X);
            var distanceSideways = MathF.Abs(Vector2.Dot(toCandidate, sidewaysDirection));
            var score = distanceAhead + (2 * distanceSideways);
            if (score < bestScore)
            {
                bestScore = score;
                _focusedId = candidate.Id;
            }
        }
    }

    private Vector2 GetPointer(float x, float y)
    {
        return _window.IsRelativeMouseMode ? new Vector2(_window.Size.Width, _window.Size.Height) / 2 : new Vector2(x, y);
    }

    private void Hover(Vector2 pointer)
    {
        var hoveredId = FindButtonUnderMouse(pointer);
        if (hoveredId != 0)
        {
            _focusedId = hoveredId;
        }
    }

    private void HoverInRelativeMouseMode()
    {
        if (_window.IsRelativeMouseMode)
        {
            Hover(GetPointer(0, 0));
        }
    }

    private int FindButtonUnderMouse(Vector2 mousePosition)
    {
        IsMouseOverPanel = false;
        for (var i = _drawOrder.Count - 1; i >= 0; i--)
        {
            var panelIndex = _drawOrder[i];
            var panel = _panels[panelIndex];
            if (panel.Placement.IsMouseTransparent || !TryGetPositionInPanel(panel, mousePosition, out var positionInPanel))
            {
                continue;
            }

            IsMouseOverPanel = true;
            for (var j = _focusables.Count - 1; j >= 0; j--)
            {
                var focusable = _focusables[j];
                if (focusable.PanelIndex == panelIndex && IsInside(positionInPanel, focusable.Position, focusable.Size))
                {
                    return focusable.Id;
                }
            }

            return 0;
        }

        return 0;
    }

    private bool TryGetPositionInPanel(
        in UIPanel panel,
        Vector2 mousePosition,
        out Vector2 positionInPanel)
    {
        positionInPanel = default;
        var windowSize = new Vector2(_window.Size.Width, _window.Size.Height);
        var fromTopLeft = mousePosition / windowSize;
        var deviceCoordinates = new Vector2((fromTopLeft.X * 2) - 1, 1 - (fromTopLeft.Y * 2));
        var panelToClip = panel.Placement.Transform * panel.Placement.ViewProjection;
        if (!Matrix4x4.Invert(panelToClip, out var clipToPanel))
        {
            return false;
        }

        var nearClip = Vector4.Transform(new Vector4(deviceCoordinates, 0, 1), clipToPanel);
        var farClip = Vector4.Transform(new Vector4(deviceCoordinates, 1, 1), clipToPanel);
        if (nearClip.W == 0 || farClip.W == 0)
        {
            return false;
        }

        var near = nearClip.AsVector3() / nearClip.W;
        var far = farClip.AsVector3() / farClip.W;
        var nearToFar = far - near;
        if (MathF.Abs(nearToFar.Z) < 1e-6f)
        {
            return false;
        }

        var alongRay = -near.Z / nearToFar.Z;
        if (alongRay is < 0 or > 1)
        {
            return false;
        }

        var onPlane = near + (nearToFar * alongRay);
        positionInPanel = new Vector2(onPlane.X, onPlane.Y);
        return IsInside(positionInPanel, Vector2.Zero, panel.Size);
    }

    private static bool IsInside(
        Vector2 position,
        Vector2 topLeft,
        Vector2 size)
    {
        var fromTopLeft = position - topLeft;
        return fromTopLeft.X >= 0 && fromTopLeft.Y >= 0 && fromTopLeft.X < size.X && fromTopLeft.Y < size.Y;
    }

    private record struct UIFocusable(
        int Id,
        int PanelIndex,
        Vector2 Position,
        Vector2 Size);
}
