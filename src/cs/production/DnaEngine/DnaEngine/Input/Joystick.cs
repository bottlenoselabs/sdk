// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Any device with buttons and axes, such as a flight stick or a steering wheel. Which button or axis is where is different for each. A
///     gamepad is one too, but <see cref="Gamepad" /> knows its buttons. See <see cref="Application.Joysticks" />.
/// </summary>
[PublicAPI]
public sealed unsafe class Joystick : NativeHandleTyped<SDL_Joystick>
{
    /// <summary>
    ///     Gets the number of this joystick. No other one has it while the application runs, also not the same device after it's connected again.
    /// </summary>
    public int Id { get; }

    /// <summary>
    ///     Gets the name, such as of the product.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets a value indicating whether it's a gamepad too, which is in <see cref="Application.Gamepads" /> with the same number.
    /// </summary>
    public bool IsGamepad { get; }

    /// <summary>
    ///     Gets the number of axes: what moves from one side to the other.
    /// </summary>
    public int AxesCount { get; }

    /// <summary>
    ///     Gets the number of buttons.
    /// </summary>
    public int ButtonsCount { get; }

    /// <summary>
    ///     Gets the number of hats, which are pressed in one of eight directions.
    /// </summary>
    public int HatsCount { get; }

    /// <summary>
    ///     Gets the number of balls, which are turned in any direction.
    /// </summary>
    public int BallsCount { get; }

    internal Joystick(SDL_Joystick* handle)
        : base(handle)
    {
        var id = SDL_GetJoystickID(handle);
        Id = (int)id.Data;
        Name = CString.ToString(SDL_GetJoystickName(handle));
        IsGamepad = SDL_IsGamepad(id);

        // -1 if it's disconnected already
        AxesCount = Math.Max(SDL_GetNumJoystickAxes(handle), 0);
        ButtonsCount = Math.Max(SDL_GetNumJoystickButtons(handle), 0);
        HatsCount = Math.Max(SDL_GetNumJoystickHats(handle), 0);
        BallsCount = Math.Max(SDL_GetNumJoystickBalls(handle), 0);
    }

    /// <summary>
    ///     Gets where an axis is now.
    /// </summary>
    /// <param name="axis">The index, from 0 to <see cref="AxesCount" /> - 1.</param>
    /// <returns>From -1 to 1. It can be a little off 0 when nobody touches it. It's 0 when the joystick is disconnected.</returns>
    public float GetAxis(int axis)
    {
        ThrowIfOutOfRange(axis, AxesCount);
        return IsDisposed ? 0 : NormalizeAxis(SDL_GetJoystickAxis(HandleTyped, axis));
    }

    /// <summary>
    ///     Gets whether a button is pressed down now.
    /// </summary>
    /// <param name="button">The index, from 0 to <see cref="ButtonsCount" /> - 1.</param>
    /// <returns><c>true</c> if it's pressed down; otherwise, <c>false</c>, also when the joystick is disconnected.</returns>
    public bool IsButtonDown(int button)
    {
        ThrowIfOutOfRange(button, ButtonsCount);
        return !IsDisposed && SDL_GetJoystickButton(HandleTyped, button);
    }

    /// <summary>
    ///     Gets the directions that a hat is pressed in now.
    /// </summary>
    /// <param name="hat">The index, from 0 to <see cref="HatsCount" /> - 1.</param>
    /// <returns>The directions. It's <see cref="JoystickHat.None" /> when the joystick is disconnected.</returns>
    public JoystickHat GetHat(int hat)
    {
        ThrowIfOutOfRange(hat, HatsCount);
        return IsDisposed ? JoystickHat.None : (JoystickHat)SDL_GetJoystickHat(HandleTyped, hat);
    }

    internal static float NormalizeAxis(short value)
    {
        // There's one more negative value than positive ones
        return Math.Max((float)value / short.MaxValue, -1);
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        // The garbage collector isn't on the main thread
        if (isDisposing)
        {
            SDL_CloseJoystick(HandleTyped);
        }

        base.Dispose(isDisposing);
    }

    private static void ThrowIfOutOfRange(int index, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
    }
}
