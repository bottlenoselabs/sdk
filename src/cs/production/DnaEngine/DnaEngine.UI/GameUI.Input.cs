// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.UI;

// Buttons, and the focus that the keyboard and gamepads move between them. Events come between frames, so they find buttons where the
// last frame put them, and a press shows in the next frame
public sealed partial class GameUI
{
    // A gamepad's direction held moves the focus again after the first delay, then after each repeat delay
    private static readonly TimeSpan RepeatFirstDelay = TimeSpan.FromSeconds(0.4);
    private static readonly TimeSpan RepeatDelay = TimeSpan.FromSeconds(0.12);

    // How far a gamepad's stick is pushed, from 0 to 1, to move the focus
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

    /// <summary>
    ///     Gets a value indicating whether the player asked to go back in this frame, such as to close a menu: with Escape, Backspace or a
    ///     gamepad's east button.
    /// </summary>
    public bool IsCancelPressed => _isCancelPressed;

    /// <summary>
    ///     Gets a value indicating whether the mouse is over a panel, so a click is for the user interface rather than for the game. In
    ///     <see cref="Window.IsRelativeMouseMode">relative mouse mode</see>, such as in a first-person game whose mouse looks around, the
    ///     mouse points at the window's middle.
    /// </summary>
    public bool IsMouseOverPanel { get; private set; }

    /// <summary>
    ///     Gives an event to the user interface. Call it for every event, from <see cref="Application.OnEvent" />.
    /// </summary>
    /// <param name="e">The event.</param>
    public void HandleEvent(in SDL_Event e)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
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
                // A click is a press and a release on the same button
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

    /// <summary>
    ///     Begins a button with what's in it, such as an icon and a text, in a column in its middle, until <see cref="EndButton()" />.
    /// </summary>
    /// <param name="id">The button's ID, the same each frame and different from its panel's other buttons'.</param>
    /// <param name="size">The button's width and height. 0 for either fits what's in it, with padding.</param>
    /// <param name="isSelected">Whether it's selected, such as the tab that's open: it looks as <see cref="UIStyle.SelectedButton" />.</param>
    /// <param name="alignment">
    ///     Where what's in it is: in the middle, the default; or at the top, across it as this says, such as at the left for the lines of a
    ///     list.
    /// </param>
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

    /// <summary>
    ///     Ends the button that <see cref="BeginButton" /> began.
    /// </summary>
    /// <returns>Whether the button was pressed.</returns>
    public bool EndButton()
    {
        return EndButton(out _);
    }

    /// <summary>
    ///     Ends the button that <see cref="BeginButton" /> began.
    /// </summary>
    /// <param name="isFocused">Whether the button has the focus, such as to show what it's for elsewhere.</param>
    /// <returns>Whether the button was pressed.</returns>
    public bool EndButton(out bool isFocused)
    {
        var buttonId = Current.ButtonId;
        var (position, size) = Pop(ContainerKind.Button);
        _focusables.Add(new UIFocusable(buttonId, _panels.Count - 1, position, size));
        isFocused = buttonId == _focusedId;
        return buttonId == _clickedId;
    }

    /// <summary>
    ///     Adds a button with a text in it.
    /// </summary>
    /// <param name="label">The text, which is also its ID: give buttons with the same text in a panel IDs with <see cref="BeginButton" />.</param>
    /// <param name="size">The button's width and height. 0 for either fits the text, with padding.</param>
    /// <param name="isSelected">Whether it's selected, such as the tab that's open.</param>
    /// <returns>Whether the button was pressed.</returns>
    public bool Button(
        ReadOnlySpan<char> label,
        Vector2 size = default,
        bool isSelected = false)
    {
        BeginButton(string.GetHashCode(label, StringComparison.Ordinal), size, isSelected);
        Text(label);
        return EndButton();
    }

    /// <summary>
    ///     Gives a button the focus, such as the first one of a menu that opens.
    /// </summary>
    /// <param name="panelId">The ID of the button's panel.</param>
    /// <param name="id">The button's ID, or for <see cref="Button" />, its text's hash code.</param>
    public void Focus(int panelId, int id)
    {
        _focusedId = ToButtonId(panelId, id);
    }

    /// <summary>
    ///     Finds where a button was in the window in the last frame, such as to point at it in a tutorial.
    /// </summary>
    /// <param name="panelId">The ID of the button's panel.</param>
    /// <param name="id">The button's ID, or for <see cref="Button" />, its text's hash code.</param>
    /// <param name="windowPosition">Where the button's middle is, in the window's coordinates, as the mouse's are.</param>
    /// <returns>Whether the button was there, in front of the camera.</returns>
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
        // Never 0, which is no button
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

        // The focused button is gone, such as when a menu closes: the first one gets the focus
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
                // Back to the stick's direction, if it's held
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

        // The stick moves the focus when it's pushed far enough in a direction, the one it's pushed most in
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
        // The mouse's press ends when its button is released
        if (!_isMouseDown)
        {
            _pressedId = 0;
        }
    }

    // To the closest button in the direction, in the focused one's panel, where being off to the side counts twice as much as distance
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

    // The panel that's drawn last under the mouse has it, and the button in it under the mouse, if there is one
    // Where the mouse points in the window: its middle in relative mouse mode, where the mouse only moves, such as to look around
    private Vector2 GetPointer(float x, float y)
    {
        return _window.IsRelativeMouseMode ? new Vector2(_window.Size.Width, _window.Size.Height) / 2 : new Vector2(x, y);
    }

    // The button under the mouse gets the focus
    private void Hover(Vector2 pointer)
    {
        var hoveredId = FindButtonUnderMouse(pointer);
        if (hoveredId != 0)
        {
            _focusedId = hoveredId;
        }
    }

    // In relative mouse mode, the world moves under the window's middle even when the mouse doesn't, such as when the player walks: so
    // what's there is found each frame, among the panels of the frame before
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

    // The mouse is a ray from the camera, which crosses the panel's plane where its z is 0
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

        // How far along the ray the plane is: outside 0 to 1, it's behind the camera or past what it sees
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
