// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using bottlenoselabs.SDL;

namespace SdlExamples;

/// <summary>
///     One example. <see cref="Game" /> creates it when it's shown, and stops it when another one is.
/// </summary>
internal abstract class Example(Game game)
{
    /// <summary>
    ///     The size that the examples draw for. The renderer fits it into the window.
    /// </summary>
    public const int Width = 640;

    /// <inheritdoc cref="Width" />
    public const int Height = 480;

    /// <summary>
    ///     Gets or sets how long the example has been running.
    /// </summary>
    public TimeSpan Time { get; set; }

    /// <summary>
    ///     Gets the size of the window that the example starts with, if it's another one than usual.
    /// </summary>
    public virtual Size StartWindowSize => new() { Width = Width, Height = Height };

    /// <summary>
    ///     Gets a value indicating whether keys 1 and 2 are for the example, instead of going to the previous and the next one.
    /// </summary>
    public virtual bool UsesNumberKeys => false;

    protected Game Game { get; } = game;

    protected Renderer2D Renderer => Game.Window.Renderer!;

    /// <summary>
    ///     Gets a number that goes from 1 to -1 in a second, back to 1 in the next one, and so on.
    /// </summary>
    protected float Swing
    {
        get
        {
            var seconds = (float)(Time.TotalSeconds % 2);
            return seconds < 1 ? 1 - (seconds * 2) : (seconds * 2) - 3;
        }
    }

    /// <summary>
    ///     Creates what the example needs.
    /// </summary>
    /// <returns><c>false</c> if something couldn't be created. The engine logs why.</returns>
    public virtual bool TryStart()
    {
        return true;
    }

    /// <summary>
    ///     Disposes what <see cref="TryStart" /> created, also if it failed halfway.
    /// </summary>
    public virtual void OnStop()
    {
    }

    public virtual void OnKeyDown(in KeyboardEvent e)
    {
    }

    public virtual void OnKeyUp(in KeyboardEvent e)
    {
    }

    public virtual void OnKeyboardDisconnected(int keyboardId)
    {
    }

    public virtual void OnFileDropped(in FileDropEvent e)
    {
    }

    public virtual void OnMouseMove(in MouseMoveEvent e)
    {
    }

    public virtual void OnMouseDown(in MouseButtonEvent e)
    {
    }

    public virtual void OnMouseUp(in MouseButtonEvent e)
    {
    }

    public virtual void OnMouseWheel(in MouseWheelEvent e)
    {
    }

    public virtual void OnMouseDisconnected(int mouseId)
    {
    }

    public virtual void OnJoystickConnected(Joystick joystick)
    {
    }

    public virtual void OnJoystickDisconnected(Joystick joystick)
    {
    }

    public virtual void OnJoystickButtonDown(in JoystickButtonEvent e)
    {
    }

    public virtual void OnJoystickButtonUp(in JoystickButtonEvent e)
    {
    }

    public virtual void OnJoystickAxisMove(in JoystickAxisEvent e)
    {
    }

    public virtual void OnJoystickHatMove(in JoystickHatEvent e)
    {
    }

    public virtual void OnJoystickBallMove(in JoystickBallEvent e)
    {
    }

    public virtual void OnJoystickBatteryChanged(in JoystickBatteryEvent e)
    {
    }

    public virtual void OnGamepadConnected(Gamepad gamepad)
    {
    }

    public virtual void OnGamepadDisconnected(Gamepad gamepad)
    {
    }

    public virtual void OnGamepadButtonDown(in GamepadButtonEvent e)
    {
    }

    public virtual void OnGamepadButtonUp(in GamepadButtonEvent e)
    {
    }

    public virtual void OnGamepadAxisMove(in GamepadAxisEvent e)
    {
    }

    public virtual void OnPenMove(in PenMoveEvent e)
    {
    }

    public virtual void OnPenAxisChanged(in PenAxisEvent e)
    {
    }

    public virtual void OnCameraApproved(Camera camera)
    {
    }

    public virtual void OnCameraDenied(Camera camera)
    {
    }

    public virtual void OnUpdate(TimeSpan deltaTime)
    {
    }

    /// <summary>
    ///     Draws one frame.
    /// </summary>
    public abstract void OnDraw();

    /// <summary>
    ///     Writes a text with its center at a position from the left.
    /// </summary>
    protected void DrawCenteredText(
        string text,
        float centerX,
        float y)
    {
        var width = text.Length * Renderer2D.DebugTextCharacterSize;
        Renderer.RenderDebugText(text, centerX - (width / 2f), y);
    }

    /// <summary>
    ///     Loads an image to draw. A <see cref="Surface" /> has its pixels for the CPU, and a <see cref="Texture" /> for the GPU.
    /// </summary>
    protected bool TryLoadTexture(string path, [NotNullWhen(true)] out Texture? texture)
    {
        texture = null;
        if (!Game.FileSystem.TryLoadImage(path, out var surface))
        {
            return false;
        }

        using (surface)
        {
            texture = Renderer.CreateTextureFrom(surface);
            return true;
        }
    }
}
