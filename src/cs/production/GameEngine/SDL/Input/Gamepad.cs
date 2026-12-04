// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL;

/// <summary>
///     A gamepad, such as of an Xbox or a PlayStation. All of them have the same buttons, sticks and triggers here. See
///     <see cref="Application.Gamepads" />.
/// </summary>
[PublicAPI]
public sealed unsafe class Gamepad : NativeHandleTyped<SDL_Gamepad>
{
    /// <summary>
    ///     Gets the number of this gamepad. No other one has it while the application runs, also not the same device after it's connected again.
    /// </summary>
    public int Id { get; }

    /// <summary>
    ///     Gets the name, such as of the product.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets which buttons and axes of the device are which ones of the gamepad, in SDL's format, or an empty string if that isn't known.
    /// </summary>
    public string Mapping { get; }

    /// <summary>
    ///     Gets where the left stick is now. X and Y go from -1, left and up, to 1, right and down. They can be a little off 0 when nobody
    ///     touches it.
    /// </summary>
    public Vector2 LeftStick => new(GetAxis(GamepadAxis.LeftX), GetAxis(GamepadAxis.LeftY));

    /// <summary>
    ///     Gets where the right stick is now, as for <see cref="LeftStick" />.
    /// </summary>
    public Vector2 RightStick => new(GetAxis(GamepadAxis.RightX), GetAxis(GamepadAxis.RightY));

    /// <summary>
    ///     Gets how far the left trigger is pulled now, from 0 to 1.
    /// </summary>
    public float LeftTrigger => GetAxis(GamepadAxis.LeftTrigger);

    /// <summary>
    ///     Gets how far the right trigger is pulled now, from 0 to 1.
    /// </summary>
    public float RightTrigger => GetAxis(GamepadAxis.RightTrigger);

    internal Gamepad(SDL_Gamepad* handle)
        : base(handle)
    {
        Id = (int)SDL_GetGamepadID(handle).Data;
        Name = CString.ToString(SDL_GetGamepadName(handle));

        // A copy that's ours to free
        var mapping = SDL_GetGamepadMapping(handle);
        Mapping = CString.ToString(mapping);
        SDL_free((void*)(IntPtr)mapping);
    }

    /// <summary>
    ///     Gets SDL's name of a button, as in <see cref="Mapping" />, such as <c>a</c> for <see cref="GamepadButton.South" />. It's the same for
    ///     all gamepads, so it isn't always what's written on the button.
    /// </summary>
    /// <param name="button">The button.</param>
    /// <returns>The name.</returns>
    public static string GetMappingName(GamepadButton button)
    {
        return CString.ToString(SDL_GetGamepadStringForButton((SDL_GamepadButton)button));
    }

    /// <summary>
    ///     Gets SDL's name of an axis, as in <see cref="Mapping" />, such as <c>leftx</c> for <see cref="GamepadAxis.LeftX" />.
    /// </summary>
    /// <param name="axis">The axis.</param>
    /// <returns>The name.</returns>
    public static string GetMappingName(GamepadAxis axis)
    {
        return CString.ToString(SDL_GetGamepadStringForAxis((SDL_GamepadAxis)axis));
    }

    /// <summary>
    ///     Gets where a stick or a trigger is now.
    /// </summary>
    /// <param name="axis">The direction of the stick, or the trigger.</param>
    /// <returns>From -1 to 1, or from 0 to 1 for a trigger. It's 0 when the gamepad is disconnected.</returns>
    public float GetAxis(GamepadAxis axis)
    {
        return IsDisposed ? 0 : Joystick.NormalizeAxis(SDL_GetGamepadAxis(HandleTyped, (SDL_GamepadAxis)axis));
    }

    /// <summary>
    ///     Gets whether a button is pressed down now.
    /// </summary>
    /// <param name="button">The button.</param>
    /// <returns><c>true</c> if it's pressed down; otherwise, <c>false</c>, also when the gamepad is disconnected or doesn't have the button.</returns>
    public bool IsButtonDown(GamepadButton button)
    {
        return !IsDisposed && SDL_GetGamepadButton(HandleTyped, (SDL_GamepadButton)button);
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        // The garbage collector isn't on the main thread
        if (isDisposing)
        {
            SDL_CloseGamepad(HandleTyped);
        }

        base.Dispose(isDisposing);
    }
}
