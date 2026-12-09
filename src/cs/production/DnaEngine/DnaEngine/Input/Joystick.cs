// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class Joystick : NativeHandleTyped<SDL_Joystick>
{
    public int Id { get; }

    public string Name { get; }

    public bool IsGamepad { get; }

    public int AxesCount { get; }

    public int ButtonsCount { get; }

    public int HatsCount { get; }

    public int BallsCount { get; }

    internal Joystick(SDL_Joystick* handle)
        : base(handle)
    {
        var id = SDL_GetJoystickID(handle);
        Id = (int)id.Data;
        Name = CString.ToString(SDL_GetJoystickName(handle));
        IsGamepad = SDL_IsGamepad(id);

        AxesCount = Math.Max(SDL_GetNumJoystickAxes(handle), 0);
        ButtonsCount = Math.Max(SDL_GetNumJoystickButtons(handle), 0);
        HatsCount = Math.Max(SDL_GetNumJoystickHats(handle), 0);
        BallsCount = Math.Max(SDL_GetNumJoystickBalls(handle), 0);
    }

    public float GetAxis(int axis)
    {
        ThrowIfOutOfRange(axis, AxesCount);
        return IsDisposed ? 0 : NormalizeAxis(SDL_GetJoystickAxis(HandleTyped, axis));
    }

    public bool IsButtonDown(int button)
    {
        ThrowIfOutOfRange(button, ButtonsCount);
        return !IsDisposed && SDL_GetJoystickButton(HandleTyped, button);
    }

    public JoystickHat GetHat(int hat)
    {
        ThrowIfOutOfRange(hat, HatsCount);
        return IsDisposed ? JoystickHat.None : (JoystickHat)SDL_GetJoystickHat(HandleTyped, hat);
    }

    internal static float NormalizeAxis(short value)
    {
        return Math.Max((float)value / short.MaxValue, -1);
    }

    protected override void Dispose(bool isDisposing)
    {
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
